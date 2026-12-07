using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    internal async Task RunSmokeTestAsync(bool verifyCollector)
    {
        try
        {
            Log.Information("Desktop verification started");
            if (Environment.GetCommandLineArgs().Contains("--verify-portable"))
                await VerifyPortableAsync(_lifetime.Token);
            var commandLine = Environment.GetCommandLineArgs();
            var presentMon = Array.IndexOf(commandLine, "--verify-presentmon");
            if (presentMon >= 0 && presentMon + 1 < commandLine.Length)
                await VerifyPresentMonAsync(commandLine[presentMon + 1], _lifetime.Token);
            if (verifyCollector)
            {
                await ViewModel.RefreshAsync(_lifetime.Token);
                Require(ViewModel.Overview?.Live is not null && ViewModel.ConnectionError is null, "Collector overview");
                await ViewModel.RefreshCatalogAsync(_lifetime.Token);
                var now = DateTimeOffset.UtcNow;
                var history = await ViewModel.SeriesAsync(new(now.AddHours(-1), now.AddSeconds(1)), HistoryMetric.Percent, null, _lifetime.Token);
                if (ViewModel.Overview!.Live!.Snapshot.Total.Percent.HasValue)
                    Require(history.Points.Length > 0, "Battery series from collector");
                var sessions = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage),
                    _lifetime.Token);
                Require(sessions.Items.Length > 0, "Session page from collector");
                if (Environment.GetCommandLineArgs().Contains("--verify-recording"))
                    await VerifyRecordingAsync(sessions, _lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-hardware"))
                    await VerifyHardwareAsync(_lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-applications"))
                    await VerifyApplicationsAsync(_lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-analysis"))
                    await VerifyAnalysisAsync(sessions, _lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-benchmarks"))
                    await VerifyBenchmarksAsync(_lifetime.Token);
                var args = Environment.GetCommandLineArgs();
                var importIndex = Array.IndexOf(args, "--verify-report");
                if (importIndex >= 0 && importIndex < args.Length - 1)
                    await VerifyImportAndBackupAsync(args[importIndex + 1], _lifetime.Token);
            }

            if (Environment.GetCommandLineArgs().Contains("--verify-tray"))
            {
                Require(_tray?.IsRegistered == true, "Tray icon registration");
                Require(_tray!.VerifyPopup(passive: true), "Passive tray popup");
                Require(_tray.VerifyPopup(passive: false), "Compact tray window");
                HideMain();
                Require(!AppWindow.IsVisible && _tray?.IsRegistered == true, "Hide window while keeping the notification icon");
                ShowMain();
            }
            if (Environment.GetCommandLineArgs().Contains("--verify-surfaces"))
            {
                Log.Information("Verifying floating display windows");
                Require(_extras is not null && await _extras.VerifySurfacesAsync(), "Widget and click-through overlay window lifecycle");
                Log.Information("Floating display verification passed");
            }
            if (Environment.GetCommandLineArgs().Contains("--verify-notification"))
                Require(_tray?.Notify(T("AppTitle"), T("NotificationTestMessage"), warning: false) == true, "Native notification accepted");

            foreach (var item in Navigation.MenuItems.Concat(Navigation.FooterMenuItems).OfType<NavigationViewItem>())
            {
                Navigation.SelectedItem = item;
                Require(ViewModel.PageTitle == (string)item.Content && PageContent.Children.Count > 0, "Navigation and content");
            }

            var before = ViewModel.Preferences;
            foreach (var (theme, expected) in new[]
            {
                (AppTheme.Light, ElementTheme.Light), (AppTheme.Dark, ElementTheme.Dark), (AppTheme.System, ElementTheme.Default)
            })
            {
                ViewModel.Preferences = before with { Theme = theme };
                ApplyTheme();
                Require(ThemeRoot.RequestedTheme == expected, "Theme");
            }

            foreach (var (language, dashboard) in new[] { ("de-DE", "Übersicht"), ("en-US", "Dashboard") })
            {
                ViewModel.Preferences = before with { Language = language };
                ViewModel.UpdateLanguage();
                Require(T("Dashboard") == dashboard, "Language");
            }

            ViewModel.Preferences = before;
            ViewModel.UpdateLanguage();
            foreach (var profile in Enum.GetValues<TooltipProfile>())
                Require(DesktopPreferences.Fields(profile).Length > 0, "Tooltip profile");
            AppWindow.Resize(new(640, 480));
            await Task.Delay(150, _lifetime.Token);
            Log.Information("Desktop smoke test passed");
        }
        catch (Exception exception) when (exception is InvalidOperationException or CollectorUnavailableException or
            ArgumentException or System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Environment.ExitCode = 1;
            Log.Error("Desktop smoke test failed ({Check})", exception.Message);
        }
        finally { Quit(); }
    }

    private async Task VerifyPortableAsync(CancellationToken token)
    {
        Require(_companions.Paths.PortableRoot is not null, "Portable root selected from marker");
        Require(_tray?.IsRegistered == true, "Portable tray icon");
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await ViewModel.RefreshAsync(token);
            if (ViewModel.Overview?.Live is not null && ViewModel.ConnectionError is null)
                break;
            await Task.Delay(350, token);
        }
        Require(ViewModel.Overview?.Live is not null && ViewModel.ConnectionError is null, "Portable collector started");
        var first = ViewModel.Overview!.Live!.Snapshot.CapturedAt;
        HideMain();
        Require(!AppWindow.IsVisible && _tray?.IsRegistered == true, "Portable recording hides to tray");
        await Task.Delay(3500, token);
        await ViewModel.RefreshAsync(token);
        Require(ViewModel.Overview?.Live?.Snapshot.CapturedAt > first, "Portable collector still records with Dashboard hidden");
        ShowMain();
        Log.Information("Portable tray recording verification passed");
    }

    private static async Task VerifyPresentMonAsync(string executable, CancellationToken token)
    {
        Log.Information("Verifying PresentMon ETW capture");
        using var capture = new PresentMonCapture();
        capture.Update(new(true, executable, "powershell.exe"), wanted: true);
        for (var attempt = 0; attempt < 65 && capture.Recent(DateTimeOffset.UtcNow).Length < 100; attempt++)
            await Task.Delay(350, token);
        var frames = capture.Recent(DateTimeOffset.UtcNow);
        Require(frames.Length >= 100 && capture.Error is null &&
            frames.All(frame => frame.Milliseconds is > 0 and <= 2000), FormattableString.Invariant(
                $"PresentMon ETW frames ({frames.Length}, {capture.Error ?? "no reported error"})"));
        Log.Information("PresentMon integration verification passed ({Frames} frame samples)", frames.Length);
    }

    private async Task VerifyImportAndBackupAsync(string file, CancellationToken token)
    {
        ParsedBatteryReport document;
        using (var stream = File.OpenRead(file))
            document = BatteryReportParser.Parse(stream);
        Require(document.Header.Batteries.Length > 0 && document.Readings.Length > 0, "XML normalized records");
        var archive = await ImportReportAsync(document, token);
        var duplicate = await ImportReportAsync(document, token);
        Require(archive is { Duplicate: false } && duplicate is { Duplicate: true } && archive.Id == duplicate.Id, "Report deduplication");
        var list = await ViewModel.RequestAsync<ImportedReport[]>(new(CollectorProtocol.Version, CollectorOperation.ImportedReports), token);
        Require(list.Any(item => item.Id == archive.Id && item.Source == "WindowsBatteryReportXml"), "Archive provenance");
        var rows = await ViewModel.RequestAsync<ReportReading[]>(new(CollectorProtocol.Version, CollectorOperation.ImportedReportRows,
            Limit: 5, SessionId: archive.Id), token);
        Require(rows.SequenceEqual(document.Readings.Take(5)), "Stored XML readings");
        var backup = await ViewModel.RequestAsync<DatabaseBackup>(new(CollectorProtocol.Version, CollectorOperation.CreateBackup), token);
        var restored = await ViewModel.RequestAsync<DatabaseBackup>(new(CollectorProtocol.Version, CollectorOperation.RestoreBackup, Backup: backup.Name), token);
        Require(restored.Bytes > 0 && restored.Name != backup.Name && restored.Name.StartsWith("restored-", StringComparison.Ordinal), "SQLite backup and restore copy");
        Log.Information("Report import, deduplication and backup verification passed");
    }

    private async Task VerifyRecordingAsync(SessionPage sessions, CancellationToken token)
    {
        var existing = ViewModel.Overview!.Recording;
        var original = sessions.Items[0];
        var note = new SessionAnnotation("Desktop smoke check", "verification");
        Require(await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.SaveAnnotation,
            SessionId: original.Session.Id, Annotation: note), token), "Save session note");
        var updated = await ViewModel.RequestAsync<SessionDetails>(new(CollectorProtocol.Version, CollectorOperation.SessionDetails,
            SessionId: original.Session.Id), token);
        Require(updated.Annotation == note, "Read session note");
        try
        {
            var paused = await SaveRecordingAsync(existing with { Paused = true }, token);
            Require(paused.Paused, "Pause IPC");
            await Task.Delay(TimeSpan.FromSeconds(2), token);
            await ViewModel.RefreshAsync(token);
            var before = ViewModel.Overview!;
            await Task.Delay(TimeSpan.FromSeconds(2), token);
            await ViewModel.RefreshAsync(token);
            var after = ViewModel.Overview!;
            Require(after.Database.Samples == before.Database.Samples && after.Live!.Utc > before.Live!.Utc,
                "Pause preserved live readings and suspended writes");
        }
        finally
        {
            var resumed = await SaveRecordingAsync(existing, token);
            Require(resumed == existing, "Resume IPC");
        }
        await Task.Delay(TimeSpan.FromSeconds(2), token);
        var now = DateTimeOffset.UtcNow;
        var series = await ViewModel.SeriesAsync(new(now.AddHours(-1), now.AddSeconds(1)), HistoryMetric.Percent, null, token);
        Require(series.Markers.Any(marker => marker.Kind == "RecordingResumed") &&
            series.Markers.Any(marker => marker.Kind == "Gap"), "Pause boundary and recording gap");
    }

    private async Task VerifyHardwareAsync(CancellationToken token)
    {
        using var session = System.Diagnostics.Process.GetCurrentProcess();
        if (Environment.GetCommandLineArgs().Contains("--verify-agent"))
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(12);
            while (true)
            {
                var agent = await ViewModel.ReadHardwareAsync(token);
                if (agent.Frames.Any(frame => frame.Provider == HardwareProvider.Display && frame.Status == ProviderAvailability.Available))
                    break;
                Require(DateTimeOffset.UtcNow < deadline, "Standalone user session agent");
                await Task.Delay(TimeSpan.FromMilliseconds(500), token);
            }
        }
        var observed = DateTimeOffset.UtcNow;
        var display = await Task.Run(() => WindowsDisplayProvider.Read(observed), token);
        var submission = new InteractiveTelemetry(new(session.SessionId, true, observed), [display]);
        var request = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.SubmitInteractive, Interactive: submission);
        Require(!await ViewModel.RequestAsync<bool>(request with
        {
            Interactive = submission with { Context = submission.Context with { SessionId = session.SessionId + 1 } }
        }, token), "Reject a forged interactive session");
        Require(await ViewModel.RequestAsync<bool>(request, token), "Accept matching interactive session ID");
        var wait = DateTimeOffset.UtcNow.AddSeconds(22);
        HardwareOverview last;
        HistorySeries series;
        do
        {
            last = await ViewModel.ReadHardwareAsync(token);
            var now = DateTimeOffset.UtcNow;
            series = await ViewModel.HardwareSeriesAsync(new(now.AddMinutes(-2), now.AddSeconds(1)),
                new(HardwareProvider.Ram, HardwareMetric.RamUsage, ""), token);
            if (last.Frames.Any(frame => frame.Provider == HardwareProvider.Ram && frame.Status == ProviderAvailability.Available) &&
                last.Frames.Any(frame => frame.Provider == HardwareProvider.Display && frame.Status == ProviderAvailability.Available) &&
                series.Points.Length > 0)
                break;
            await Task.Delay(TimeSpan.FromSeconds(1), token);
        } while (DateTimeOffset.UtcNow < wait);
        Require(last.Frames.Any(frame => frame.Provider == HardwareProvider.Ram &&
            frame.Values.Any(value => value.Metric == HardwareMetric.RamTotal && value.Number > 0)), "Real RAM metrics");
        Require(series.Points.Length > 0, "Persisted RAM series");
        Log.Information("Hardware smoke test exposed {Providers}", string.Join(",",
            last.Frames.Where(frame => frame.Status == ProviderAvailability.Available).Select(frame => frame.Provider)));
    }

    private async Task VerifyApplicationsAsync(CancellationToken token)
    {
        var get = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.TelemetryPreferences);
        var saved = await ViewModel.RequestAsync<TelemetryPreferences>(get, token);
        Require(!saved.TrackApplications, "Application telemetry is disabled by default");
        var set = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.SaveTelemetryPreferences,
            Telemetry: saved with { TrackApplications = true });
        var active = await ViewModel.RequestAsync<TelemetryPreferences>(set, token);
        Require(active.TrackApplications && active.ApplicationGeneration != saved.ApplicationGeneration, "User opt-in");
        using var owner = System.Diagnostics.Process.GetCurrentProcess();
        using var provider = new WindowsProcessProvider();
        using var foreground = new ForegroundActivity();
        Require(foreground.Start(), "Foreground event hook");
        var at = DateTimeOffset.UtcNow;
        var first = await Task.Run(() => provider.Read(at, owner.SessionId, 20, false, false, foreground.Take(), token), token);
        Require(first.Any(process => process.Pid == owner.Id), "Owner-scoped real process capture");
        await Task.Delay(TimeSpan.FromSeconds(1), token);
        var now = DateTimeOffset.UtcNow;
        var readings = await Task.Run(() => provider.Read(now, owner.SessionId, 20, false, false, foreground.Take(), token), token);
        Require(readings.Any(process => process.Pid == owner.Id && process.ObservedSeconds > 0), "Real process timing");
        var payload = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.SubmitInteractive,
            Interactive: new(new(owner.SessionId, true, now), [], readings, active.ApplicationGeneration));
        Require(await ViewModel.RequestAsync<bool>(payload, token), "Process submission");
        var range = new HistoryWindow(at.AddMinutes(-1), now.AddSeconds(1));
        var applications = await ReadApplicationsAsync(range, new(Search: "BatteryHistory.Desktop.exe"), 12, token);
        Require(applications.Items.Length == 1, "Application resource query");
        Require(await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.DeleteApplicationHistory), token),
            "Application history deletion");
        await ViewModel.RequestAsync<bool>(payload, token);
        var removed = await ReadApplicationsAsync(range, new(), 12, token);
        var disabled = await ViewModel.RequestAsync<TelemetryPreferences>(get, token);
        Require(removed.Items.Length == 0 && !disabled.TrackApplications &&
            disabled.ApplicationGeneration != active.ApplicationGeneration, "Delete disabled recording and invalidated old frames");
        Log.Information("Application smoke test passed");
    }

    private async Task VerifyAnalysisAsync(SessionPage sessions, CancellationToken token)
    {
        var end = DateTimeOffset.UtcNow.AddSeconds(1);
        var start = end.AddHours(-2);
        var stats = await ViewModel.RequestAsync<PeriodStatistics>(new(CollectorProtocol.Version,
            CollectorOperation.HistoricalStatistics, start, end), token);
        Require(stats.ActiveSeconds > 0, "Historical session statistics");
        var session = await ReadSessionAnalysisAsync(sessions.Items[0].Session.Id, token);
        Require(session.SessionId == sessions.Items[0].Session.Id, "Session analysis correlated by ID");
        var forecast = await ViewModel.RequestAsync<ForecastReport>(new(CollectorProtocol.Version, CollectorOperation.Forecasts), token);
        Require(forecast.ReservePercent is >= 0 and <= 40, "Forecast validation");
        var findings = await ViewModel.RequestAsync<EnergyInsights>(new(CollectorProtocol.Version, CollectorOperation.EnergyInsights,
            start, end), token);
        Require(findings.ComparedSessions >= 0, "Local energy evaluation");
        Log.Information("Analysis smoke test passed");
    }

    private async Task VerifyBenchmarksAsync(CancellationToken token)
    {
        var spec = new BenchmarkSetup("Benchmark smoke", "Isolated verification", "sample", "test", "", 15, "", null);
        Task<BenchmarkRun> Control(BenchmarkAction action, Guid? id = null) =>
            ViewModel.RequestAsync<BenchmarkRun>(new(CollectorProtocol.Version, CollectorOperation.ControlBenchmark,
                Benchmark: new(action, id, action == BenchmarkAction.Start ? spec : null)), token);
        var run = await Control(BenchmarkAction.Start);
        Require(run.State == BenchmarkState.Running, "Benchmark start");
        await Task.Delay(TimeSpan.FromSeconds(2), token);
        Require((await Control(BenchmarkAction.Pause, run.Id)).State == BenchmarkState.Paused, "Benchmark pause");
        Require((await Control(BenchmarkAction.Resume, run.Id)).Intervals.Length == 2, "Benchmark resume");
        await Task.Delay(TimeSpan.FromSeconds(2), token);
        Require((await Control(BenchmarkAction.Finish, run.Id)).State == BenchmarkState.Finalizing, "Benchmark finish");
        var until = DateTimeOffset.UtcNow.AddSeconds(9);
        while (true)
        {
            var stored = await ViewModel.RequestAsync<BenchmarkRun>(new(CollectorProtocol.Version,
                CollectorOperation.BenchmarkDetails, SessionId: run.Id), token);
            if (stored is { State: BenchmarkState.Completed, Metrics: not null } && stored.ActiveSeconds > 0)
                break;
            Require(DateTimeOffset.UtcNow < until, "Benchmark results persisted");
            await Task.Delay(TimeSpan.FromMilliseconds(300), token);
        }
        Log.Information("Benchmark smoke test passed");
    }

    private static void Require(bool expected, string check)
    {
        if (!expected)
            throw new InvalidOperationException(check);
    }
}
