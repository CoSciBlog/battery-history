using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;
using BatteryHistory.Windows;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;

namespace BatteryHistory.Collector;

internal sealed class HistoryExportServer(PipeEndpoint endpoint, SqliteHistoryStore store, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var name = CollectorPipe.ExportName(endpoint.Owner, endpoint.Instance);
        var acl = CollectorPipe.Security(endpoint.Owner, endpoint.Owner);
        while (!stoppingToken.IsCancellationRequested)
        {
            using var pipe = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous, 4096, 4096, acl);
            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                await ExportAsync(pipe, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or UnauthorizedAccessException)
            {
                // Closing the save dialog, losing the client, or stopping collection ends this transfer.
            }
        }
    }

    private async Task ExportAsync(NamedPipeServerStream pipe, CancellationToken token)
    {
        try
        {
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(token);
            handshake.CancelAfter(TimeSpan.FromSeconds(4));
            var request = await CollectorProtocol.ReadAsync<HistoryExportRequest>(pipe, handshake.Token).ConfigureAwait(false);
            if (!CollectorPipe.MayRead(pipe, endpoint.Owner))
            {
                await SendAsync(pipe, CollectorProtocol.Failure("access-denied"), token).ConfigureAwait(false);
                return;
            }
            if (request.Version != CollectorProtocol.Version || !request.IsValid())
            {
                await SendAsync(pipe, CollectorProtocol.Failure(request.Version != CollectorProtocol.Version
                    ? "version" : "invalid-request"), token).ConfigureAwait(false);
                return;
            }

            var csv = new StringBuilder("timestamp_utc,interval_end_utc,battery_id,metric,value,minimum,maximum,sample_count,covered_seconds,quality_flags\r\n");
            var rows = 0;
            foreach (var row in store.ReadExport(request, clock.GetUtcNow(), token))
            {
                token.ThrowIfCancellationRequested();
                AppendRow(csv, row);
                if (++rows < 128)
                    continue;

                await SendAsync(pipe, CollectorProtocol.Success(new HistoryExportChunk(csv.ToString(), rows)), token)
                    .ConfigureAwait(false);
                csv.Clear();
                rows = 0;
            }
            await SendAsync(pipe, CollectorProtocol.Success(new HistoryExportChunk(csv.ToString(), rows, Complete: true)), token)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or SqliteException or KeyNotFoundException)
        {
            var code = exception switch
            {
                SqliteException => "database-unavailable",
                KeyNotFoundException => "session-not-found",
                _ => "invalid-request"
            };
            await SendAsync(pipe, CollectorProtocol.Failure(code), token).ConfigureAwait(false);
        }
    }

    private static async Task SendAsync(Stream pipe, CollectorReply reply, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await CollectorProtocol.WriteAsync(pipe, reply, timeout.Token).ConfigureAwait(false);
    }

    private static void AppendRow(StringBuilder csv, HistoryExportRow row)
    {
        var end = row.IntervalEnd?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        var battery = row.BatteryId;
        if (battery.Length > 0 && "=+-@\t\r\n".Contains(battery[0], StringComparison.Ordinal))
            battery = "'" + battery;
        battery = battery.Replace("\"", "\"\"", StringComparison.Ordinal);
        csv.Append(CultureInfo.InvariantCulture,
            $"{row.Timestamp.UtcDateTime:O},{end},\"{battery}\",{row.Metric},{row.Value:R},{row.Minimum:R},{row.Maximum:R},{row.Count},{row.CoveredSeconds:R},{(int)row.Quality}\r\n");
    }
}
