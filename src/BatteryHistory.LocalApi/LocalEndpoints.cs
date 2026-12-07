using System.Globalization;
using System.Net;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;

namespace BatteryHistory.LocalApi;

internal static class LocalEndpoints
{
    private static readonly string[] Capabilities =
    [
        "status", "batteries", "sessions", "history", "statistics", "system", "applications", "benchmarks", "capabilities"
    ];

    internal static void Map(WebApplication api, CollectorPipeClient collector, LocalApiConfiguration config, SemaphoreSlim concurrent)
    {
        api.Map("/{**path}", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var host = context.Request.Host;
            if (context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address) ||
                !(host.Host.Equals("127.0.0.1", StringComparison.Ordinal) || host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) ||
                host.Port != config.Port || context.Request.Headers.ContainsKey("Origin"))
                return Error(403, "loopback-only");
            if (!HttpMethods.IsGet(context.Request.Method))
            {
                context.Response.Headers.Allow = "GET";
                return Error(405, "method-not-allowed");
            }

            var auth = context.Request.Headers.Authorization;
            if (auth.Count != 1 || auth[0] is not { } header || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
                !config.Authorizes(header[7..]))
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
                return Error(401, "unauthorized");
            }

            if (!concurrent.Wait(0, context.RequestAborted))
                return Error(429, "busy");
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
                timeout.CancelAfter(TimeSpan.FromSeconds(4));
                return await ReadAsync(context.Request, collector, config, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
            {
                return Error(504, "collector-timeout");
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                return Error(503, "collector-unavailable");
            }
            finally { concurrent.Release(); }
        });
    }

    private static async Task<IResult> ReadAsync(HttpRequest request, CollectorPipeClient client, LocalApiConfiguration settings,
        CancellationToken token)
    {
        var path = request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (path.Length is < 3 or > 4 || path[0] != "api" || path[1] != "v1" || !Capabilities.Contains(path[2], StringComparer.Ordinal))
            return Error(404, "not-found");
        var kind = path[2];
        if (path.Length == 4 && kind is not ("batteries" or "sessions"))
            return Error(404, "not-found");
        if (kind == "applications" && !settings.AllowApplications)
            return Error(403, "applications-disabled");
        if (!TryRange(request.Query, out var from, out var until, out var limit))
            return Error(400, "invalid-range-or-limit");

        var alias = path.Length == 4 ? path[3] : null;
        CollectorRequest query;
        string? unit = null;
        switch (kind)
        {
            case "status":
                query = Operation(CollectorOperation.Status);
                break;
            case "batteries":
                if (alias is { Length: > 128 })
                    return Error(400, "invalid-battery-id");
                query = Operation(CollectorOperation.Overview);
                break;
            case "sessions":
                if (alias is not null)
                {
                    if (!Guid.TryParseExact(alias, "D", out var id))
                        return Error(400, "invalid-session-id");
                    query = Operation(CollectorOperation.SessionDetails) with { SessionId = id };
                }
                else
                    query = Operation(CollectorOperation.SessionPage);
                break;
            case "history":
                var raw = request.Query["metric"].ToString();
                if (raw.Length == 0)
                    raw = nameof(HistoryMetric.Percent);
                if (raw.Length > 30 || !Enum.TryParse<HistoryMetric>(raw, true, out var metric) || !Enum.IsDefined(metric))
                    return Error(400, "invalid-metric");
                var battery = request.Query["battery"].ToString();
                if (battery.Length > 128)
                    return Error(400, "invalid-battery-id");
                unit = metric switch
                {
                    HistoryMetric.Percent or HistoryMetric.Health or HistoryMetric.Wear => "%",
                    HistoryMetric.PowerW => "W", HistoryMetric.VoltageV => "V", HistoryMetric.CurrentA => "A",
                    HistoryMetric.TemperatureC => "°C", _ => "Wh"
                };
                query = Operation(CollectorOperation.Series) with { Metric = metric, BatteryId = battery.Length == 0 ? null : battery };
                break;
            case "statistics":
                query = Operation(CollectorOperation.HistoricalStatistics);
                break;
            case "system":
                query = Operation(CollectorOperation.Hardware);
                break;
            case "applications":
                query = Operation(CollectorOperation.Applications);
                break;
            case "benchmarks":
                query = Operation(CollectorOperation.Benchmarks);
                break;
            default:
                return Success(new
                {
                    operations = Capabilities, readOnly = true, loopback = true, applications = settings.AllowApplications,
                    maximumItems = CollectorProtocol.MaximumPageSize, pipeVersion = CollectorProtocol.Version,
                    batteryUnits = new { percent = "%", capacity = "Wh", power = "W", voltage = "V", current = "A", temperature = "°C" },
                    hardwareUnits = Enum.GetValues<HardwareMetric>().ToDictionary(value => value.ToString(), HardwareMetrics.Unit)
                }, null, "configured");
        }

        var reply = await client.RequestAsync(query, token).ConfigureAwait(false);
        if (reply.Error is not null)
            return Error(reply.Error switch { "invalid-request" => 400, "response-too-large" => 413, _ => 503 }, reply.Error);
        if (reply.Data is not { ValueKind: not (JsonValueKind.Undefined or JsonValueKind.Null) } data)
            return Error(404, "not-found");
        if (kind == "batteries")
        {
            var snapshot = reply.ReadData<CollectorOverview>()?.Live?.Snapshot;
            if (snapshot is null)
                return alias is null ? Success(Array.Empty<BatteryReading>(), null, "unavailable") : Error(404, "not-found");
            if (alias is null)
                return Success(snapshot.Batteries, null, snapshot.Total.Quality.ToString(), snapshot.CapturedAt, snapshot.Source.ToString());
            var pack = snapshot.Batteries.FirstOrDefault(battery => battery.Id == alias);
            return pack is null ? Error(404, "not-found")
                : Success(pack, null, pack.Quality.ToString(), snapshot.CapturedAt, pack.Source.ToString());
        }
        if (kind == "benchmarks" && !settings.AllowApplications)
        {
            var rows = reply.ReadData<BenchmarkRun[]>() ?? [];
            return Success(rows.Select(run => run with { Setup = run.Setup with
            { Application = null, FpsExecutable = null, Description = null, Notes = null, Graphics = null, Tags = null } }), null, "derived");
        }
        return Success(data, unit, kind is "history" or "statistics" or "benchmarks" ? "derived" : "reported");

        CollectorRequest Operation(CollectorOperation operation) => new(CollectorProtocol.Version, operation, from, until, limit);
    }

    private static bool TryRange(IQueryCollection query, out DateTimeOffset from, out DateTimeOffset until, out int limit)
    {
        until = DateTimeOffset.UtcNow.AddSeconds(1);
        from = until.AddDays(-1);
        limit = 60;
        var rawLimit = query["limit"].ToString();
        return (query["until"].Count == 0 || ParseTime(query["until"].ToString(), out until)) &&
            (query["from"].Count == 0 ? (from = until.AddDays(-1)) < until : ParseTime(query["from"].ToString(), out from)) &&
            from >= DateTimeOffset.UnixEpoch && until <= DateTimeOffset.UtcNow.AddDays(1) &&
            (until - from).TotalDays is > 0 and <= 3660 &&
            (rawLimit.Length == 0 || int.TryParse(rawLimit, NumberStyles.None, CultureInfo.InvariantCulture, out limit) &&
                limit is >= 1 and <= CollectorProtocol.MaximumPageSize);
    }

    private static bool ParseTime(string text, out DateTimeOffset timestamp)
    {
        timestamp = default;
        return text.Length is >= 10 and <= 64 &&
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out timestamp) &&
            timestamp >= DateTimeOffset.UnixEpoch && timestamp <= DateTimeOffset.UtcNow.AddDays(1);
    }

    private static IResult Error(int status, string code) => Results.Json(new
    {
        version = 1, timestamp = DateTimeOffset.UtcNow, error = code
    }, CollectorProtocol.Json, statusCode: status);

    private static IResult Success<T>(T value, string? unit, string quality, DateTimeOffset? captured = null,
        string source = "BatteryHistory.Collector") => Results.Json(new
        {
            version = 1, timestamp = captured ?? DateTimeOffset.UtcNow, source, quality, unit, data = value
        }, CollectorProtocol.Json);
}
