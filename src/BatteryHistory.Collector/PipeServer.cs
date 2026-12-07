using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.Extensions.Hosting;

namespace BatteryHistory.Collector;

internal sealed record PipeEndpoint(string Instance, SecurityIdentifier Client, SecurityIdentifier Owner);

internal sealed class PipeServer(PipeEndpoint endpoint, IHistoryStore store, CollectorRuntime runtime,
    RecordingOptions options, TimeProvider clock, IDesktopHistory desktop, RecordingControl recording,
    StoragePaths paths, HardwareCollector hardware, IHardwareHistory hardwareHistory, IApplicationHistory applications,
    EnergyQueries energy, IBenchmarkStore benchmarks, BenchmarkCoordinator benchmark, IReportArchive reports,
    ReportImportStaging imports, DatabaseBackups backups) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var name = CollectorPipe.Name(endpoint.Client, endpoint.Instance);
        var acl = CollectorPipe.Security(endpoint.Owner, endpoint.Client);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                using var pipe = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous, 4096, 4096, acl);
                try
                {
                    await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(4));
                    await HandleAsync(pipe, timeout.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or OperationCanceledException or UnauthorizedAccessException)
                {
                    // A stale or unauthenticated local connection cannot stop the collector.
                }
            }
        }
        catch
        {
            runtime.FatalError = true;
            throw;
        }
    }

    private async Task HandleAsync(NamedPipeServerStream pipe, CancellationToken token)
    {
        CollectorReply reply;
        try
        {
            var request = await CollectorProtocol.ReadAsync<CollectorRequest>(pipe, token).ConfigureAwait(false);
            var allowed = false;
            pipe.RunAsClient(() =>
            {
                using var identity = WindowsIdentity.GetCurrent(ifImpersonating: true);
                var isNetwork = identity?.Groups?.Any(group =>
                    group is SecurityIdentifier sid && sid.IsWellKnown(WellKnownSidType.NetworkSid)) == true;
                allowed = CollectorPipe.MayRead(identity?.User, endpoint.Client, isNetwork);
            });
            reply = allowed ? Dispatch(request, request.Operation is CollectorOperation.SubmitInteractive or CollectorOperation.SubmitBenchmarkFrames
                ? CollectorPipe.GetLocalClientSession(pipe) : null, token) : CollectorProtocol.Failure("access-denied");
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException)
        {
            reply = CollectorProtocol.Failure("invalid-request");
        }
        catch (ArgumentException)
        {
            reply = CollectorProtocol.Failure("invalid-request");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            reply = CollectorProtocol.Failure("unavailable");
        }

        try
        {
            await CollectorProtocol.WriteAsync(pipe, reply, token).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            await CollectorProtocol.WriteAsync(pipe, CollectorProtocol.Failure("response-too-large"), token).ConfigureAwait(false);
        }
    }

    private CollectorReply Dispatch(CollectorRequest request, int? clientSession, CancellationToken token)
    {
        if (request.Version != CollectorProtocol.Version)
            return CollectorProtocol.Failure("version");
        if (!Enum.IsDefined(request.Operation) || request.Limit is < 1 or > CollectorProtocol.MaximumPageSize ||
            request.From.HasValue != request.Until.HasValue || request.From >= request.Until)
            return CollectorProtocol.Failure("invalid-request");

        var from = request.From ?? clock.GetUtcNow().AddDays(-1);
        var until = request.Until ?? clock.GetUtcNow().AddSeconds(1);
        try
        {
            return request.Operation switch
            {
                CollectorOperation.Status => CollectorProtocol.Success(new { Database = store.GetStatus(), runtime.WriteError }),
                CollectorOperation.Current => CollectorProtocol.Success(store.ReadCheckpoint()?.Last),
                CollectorOperation.Batteries => CollectorProtocol.Success(store.ReadCheckpoint()?.Last.Snapshot.Batteries ?? []),
                CollectorOperation.History => CollectorProtocol.Success(store.ReadBatteryHistory(from, until, request.Limit)),
                CollectorOperation.CurrentSession => CollectorProtocol.Success(store.ReadCheckpoint()?.Current),
                CollectorOperation.Sessions => CollectorProtocol.Success(store.ReadSessions(from, until, request.Limit)),
                CollectorOperation.SystemSessions => CollectorProtocol.Success(store.ReadSystemSessions(from, until, request.Limit)),
                CollectorOperation.Settings => CollectorProtocol.Success(options),
                CollectorOperation.Capabilities => CollectorProtocol.Success(Capabilities(store.ReadCheckpoint()?.Last.Snapshot)),
                CollectorOperation.EndSession => CollectorProtocol.Success(!recording.Value.Paused &&
                    runtime.Signals.Writer.TryWrite(PowerEvent.Manual)),
                CollectorOperation.Overview => ReadOverview(),
                CollectorOperation.Catalog => CollectorProtocol.Success(desktop.ReadCatalog()),
                CollectorOperation.Series when Enum.IsDefined(request.Metric) && ValidBattery(request.BatteryId) =>
                    CollectorProtocol.Success(desktop.ReadSeries(from, until, request.Metric, request.BatteryId, request.Limit, token)),
                CollectorOperation.SessionPage when (request.Filter ?? new()) is { } filter && ValidFilter(filter) =>
                    CollectorProtocol.Success(desktop.FindSessions(request.From ?? DateTimeOffset.UnixEpoch, until, filter,
                        Math.Min(24, request.Limit), token)),
                CollectorOperation.SessionDetails when request.SessionId is Guid detailId =>
                    CollectorProtocol.Success(desktop.FindSession(detailId)),
                CollectorOperation.SaveAnnotation when request.SessionId is Guid annotationId &&
                    request.Annotation is { Note.Length: <= 4000, Tags.Length: <= 250 } annotation =>
                    CollectorProtocol.Success(desktop.SaveAnnotation(annotationId, annotation)),
                CollectorOperation.SetRecording when request.Recording is { } preference && recording.Valid(preference) =>
                    SetRecording(preference),
                CollectorOperation.Hardware => CollectorProtocol.Success(hardware.Overview()),
                CollectorOperation.TelemetryPreferences => CollectorProtocol.Success(recording.Value.Paused
                    ? hardware.Preferences with { ApplicationGeneration = null } : hardware.Preferences),
                CollectorOperation.SaveTelemetryPreferences when request.Telemetry is { } telemetry && telemetry.IsValid() =>
                    SetTelemetry(telemetry),
                CollectorOperation.HardwareEvents =>
                    CollectorProtocol.Success(hardwareHistory.ReadHardwareEvents(from, until, request.Limit)),
                CollectorOperation.HardwareSeries when request.HardwareSeries is { Device.Length: <= 80 } series
                    && Enum.IsDefined(series.Metric) && Enum.IsDefined(series.Provider) && HardwareMetrics.IsNumericSeries(series.Metric) =>
                    CollectorProtocol.Success(hardwareHistory.ReadHardwareSeries(from, until, series, request.Limit, token)),
                CollectorOperation.SubmitInteractive when request.Interactive is { } submitted && clientSession is int session =>
                    CollectorProtocol.Success(hardware.Submit(submitted, session)),
                CollectorOperation.Applications when (request.Applications ?? new()) is { } appFilter && ValidAppFilter(appFilter) =>
                    CollectorProtocol.Success(applications.ReadApplications(hardware.OperatorKey, from, until,
                        appFilter, Math.Min(request.Limit, 48), token)),
                CollectorOperation.ApplicationDetails when request.ApplicationId is > 0 and long app =>
                    CollectorProtocol.Success(applications.ReadApplication(hardware.OperatorKey, app, from, until, token)),
                CollectorOperation.ClassifyApplication when request.Classification is { Id: > 0 } label &&
                    Enum.IsDefined(label.Category) && (label.CustomCategory is null ||
                        label.CustomCategory.Length <= 80 && !label.CustomCategory.Any(char.IsControl)) =>
                    CollectorProtocol.Success(applications.SaveClassification(hardware.OperatorKey, label)),
                CollectorOperation.DeleteApplicationHistory => CollectorProtocol.Success(hardware.DeleteApplicationHistory()),
                CollectorOperation.HistoricalStatistics => CollectorProtocol.Success(energy.Statistics(from, until, token)),
                CollectorOperation.Forecasts => CollectorProtocol.Success(energy.Forecast(token)),
                CollectorOperation.SessionAnalysis when request.SessionId is Guid analysisId =>
                    CollectorProtocol.Success(energy.Session(analysisId, token)),
                CollectorOperation.EnergyInsights => CollectorProtocol.Success(energy.Insights(from, until, token)),
                CollectorOperation.ApplicationEvents =>
                    CollectorProtocol.Success(applications.ReadApplicationEvents(hardware.OperatorKey, from, until, request.Limit, token)),
                CollectorOperation.Benchmarks => CollectorProtocol.Success(benchmarks.ReadBenchmarks(from, until, Math.Min(request.Limit, 24))),
                CollectorOperation.BenchmarkDetails when request.SessionId is Guid benchmarkId =>
                    CollectorProtocol.Success(benchmarks.GetBenchmark(benchmarkId)),
                CollectorOperation.ActiveBenchmark => CollectorProtocol.Success(new ActiveBenchmarkReply(benchmark.Active)),
                CollectorOperation.ControlBenchmark when request.Benchmark is { } action && Enum.IsDefined(action.Action) =>
                    benchmark.Control(action) is { } run ? CollectorProtocol.Success(run) : CollectorProtocol.Failure("benchmark-state"),
                CollectorOperation.SubmitBenchmarkFrames when request.Frames is { } frames && clientSession is int senderSession =>
                    CollectorProtocol.Success(benchmark.Submit(frames, senderSession)),
                CollectorOperation.BeginReportImport when request.ReportHeader is { } header =>
                    imports.Begin(header) is Guid importId ? CollectorProtocol.Success(importId) : CollectorProtocol.Failure("invalid-import"),
                CollectorOperation.AppendReportImport when request.Import is { } chunk =>
                    imports.Append(chunk) ? CollectorProtocol.Success(true) : CollectorProtocol.Failure("invalid-import-chunk"),
                CollectorOperation.CommitReportImport when request.SessionId is Guid reportId =>
                    imports.Commit(reportId) is { } saved ? CollectorProtocol.Success(saved) : CollectorProtocol.Failure("incomplete-import"),
                CollectorOperation.ImportedReports => CollectorProtocol.Success(reports.ReadReports(request.Limit)),
                CollectorOperation.ImportedReportRows when request.SessionId is Guid archiveId &&
                    request.Offset is >= 0 and <= BatteryReportParser.MaximumRows =>
                    CollectorProtocol.Success(reports.ReadReportRows(archiveId, request.Offset, request.Limit)),
                CollectorOperation.CreateBackup => CollectorProtocol.Success(backups.Create()),
                CollectorOperation.ListBackups => CollectorProtocol.Success(backups.List()),
                CollectorOperation.RestoreBackup when request.Backup is { } name =>
                    backups.Restore(name) is { } restored ? CollectorProtocol.Success(restored) : CollectorProtocol.Failure("backup-not-found"),
                _ => CollectorProtocol.Failure("invalid-request")
            };
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            return CollectorProtocol.Failure("database-unavailable");
        }
    }

    private CollectorReply ReadOverview()
    {
        var checkpoint = store.ReadCheckpoint();
        var preference = recording.Value;
        return CollectorProtocol.Success(new CollectorOverview(runtime.Live, preference.Paused ? null : checkpoint?.Current,
            store.GetStatus(), preference, runtime.WriteError, paths.Data, paths.Logs));
    }

    private CollectorReply SetRecording(RecordingPreference preference)
    {
        var changed = recording.Value.Paused != preference.Paused;
        recording.Set(preference);
        if (changed)
            hardware.RecordingBoundary();
        return CollectorProtocol.Success(recording.Value);
    }

    private CollectorReply SetTelemetry(TelemetryPreferences settings)
    {
        hardware.UpdatePreferences(settings);
        return CollectorProtocol.Success(hardware.Preferences);
    }

    private static bool ValidBattery(string? id) => id is null or { Length: > 0 and <= 128 };

    private static bool ValidFilter(SessionFilter filter) =>
        Enum.IsDefined(filter.Kind) && Enum.IsDefined(filter.Order) && filter.Page is >= 0 and <= 10000 &&
        filter.Search is null or { Length: <= 150 } && ValidBattery(filter.BatteryId) &&
        ValidMinimum(filter.MinimumMinutes) && ValidMinimum(filter.MinimumWh) && ValidMinimum(filter.MinimumWatts) &&
        ValidMinimum(filter.MinimumChargeWatts) && ValidMinimum(filter.MinimumDischargeWatts);

    private static bool ValidMinimum(double? value) => value is null || value >= 0 && value <= 1_000_000;

    private static bool ValidAppFilter(ApplicationFilter filter) => filter.Page is >= 0 and <= 10000 &&
        filter.Search is null or { Length: <= 120 } && Enum.IsDefined(filter.Sort) &&
        (filter.Category is null || Enum.IsDefined(filter.Category.Value));

    private static object Capabilities(BatterySnapshot? snapshot) => new
    {
        SetupApi = WindowsApiAvailability.CanEnumerateBatteryInterfaces(),
        SystemPowerStatus = WindowsApiAvailability.CanReadSystemPowerStatus(),
        BatteryPresence = snapshot?.Presence,
        snapshot?.UnavailableInterfaces,
        Batteries = snapshot?.Batteries.Select(battery => new
        {
            battery.Id, battery.Source, battery.RelativeUnits, HasPower = battery.PowerW.HasValue,
            HasVoltage = battery.VoltageV.HasValue, HasTemperature = battery.TemperatureC.HasValue,
            HasCycles = battery.CycleCount.HasValue
        })
    };
}
