using System.Diagnostics;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;
using Windows.System;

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
            if (commandLine.Contains("--verify-background"))
            {
                Require(!AppWindow.IsVisible && _tray?.IsRegistered == true, "Background launch keeps the window hidden");
                await ViewModel.RefreshAsync(_lifetime.Token);
                var first = ViewModel.Overview?.Live?.Snapshot.CapturedAt;
                Require(first.HasValue, "In-process collector delivers measurements");
                await Task.Delay(TimeSpan.FromSeconds(6), _lifetime.Token);
                await ViewModel.RefreshAsync(_lifetime.Token);
                Require(ViewModel.Overview?.Live?.Snapshot.CapturedAt > first && !AppWindow.IsVisible, "Collector keeps sampling while hidden");

                var index = Array.IndexOf(commandLine, "--instance");
                var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add("--installed");
                start.ArgumentList.Add("--instance");
                start.ArgumentList.Add(commandLine[index + 1]);
                using var secondLaunch = Process.Start(start) ?? throw new InvalidOperationException("Second launch failed.");
                await secondLaunch.WaitForExitAsync(_lifetime.Token).WaitAsync(TimeSpan.FromSeconds(15), _lifetime.Token);
                Require(secondLaunch.ExitCode == 0 && AppWindow.IsVisible, "Second launch opens the running instance");
            }
            if (verifyCollector)
            {
                await ViewModel.RefreshAsync(_lifetime.Token);
                Require(ViewModel.Overview?.Live is not null && ViewModel.ConnectionError is null, "Collector overview");
                await ViewModel.RefreshCatalogAsync(_lifetime.Token);
                var now = DateTimeOffset.UtcNow;
                var history = await ViewModel.SeriesAsync(new(now.AddHours(-1), now.AddSeconds(1)), HistoryMetric.Percent, null, _lifetime.Token);
                if (ViewModel.Overview!.Live!.Snapshot.Total.Percent.HasValue)
                    Require(history.Points.Length > 0, "Battery series from collector");
                await VerifyDashboardAsync(history.Points.Length > 0);
                var sessions = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage),
                    _lifetime.Token);
                Require(sessions.Items.Length > 0, "Session page from collector");
                if (Environment.GetCommandLineArgs().Contains("--verify-recording"))
                    await VerifyRecordingAsync(_lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-hardware"))
                    await VerifyHardwareAsync(_lifetime.Token);
                if (Environment.GetCommandLineArgs().Contains("--verify-analysis"))
                    await VerifyAnalysisAsync(sessions, _lifetime.Token);
                if (commandLine.Contains("--verify-export"))
                    await VerifyHistoryExportAsync(sessions.Items[0].Session, _lifetime.Token);
                GoTo("Sessions");
                await VerifySessionTimelineAsync(sessions.Items[0].Session, _lifetime.Token);
                OpenSession(sessions.Items[0].Session.Id);
                var detailsDeadline = DateTimeOffset.UtcNow.AddSeconds(5);
                while (PageContent.Children.Count < 3 && DateTimeOffset.UtcNow < detailsDeadline)
                    await Task.Delay(50, _lifetime.Token);
                Require(PageContent.Children.OfType<Button>().Any(button => Equals(button.Content, T("ExportSession"))) &&
                    PageContent.Children.Count == 3, "Session details show the summary, battery chart, and CSV export");
                GoTo("CurrentSession");
                Require(ViewModel.PageTitle == T("CurrentSession") && !Navigation.IsBackEnabled &&
                    (ViewModel.Overview?.Session is null || PageContent.Children.OfType<Button>()
                        .Any(button => Equals(button.Content, T("ExportSession")))),
                    "The sidebar opens the current session");
                var args = Environment.GetCommandLineArgs();
                var importIndex = Array.IndexOf(args, "--verify-report");
                if (importIndex >= 0 && importIndex < args.Length - 1)
                    await VerifyImportAndBackupAsync(args[importIndex + 1], _lifetime.Token);
            }

            if (Environment.GetCommandLineArgs().Contains("--verify-tray"))
            {
                var tray = _tray ?? throw new InvalidOperationException("Tray controller is unavailable.");
                Require(tray.IsRegistered, "Tray icon registration");
                Require(tray.VerifyPopup(passive: true), "Passive tray popup shows four rows");
                Require(tray.VerifyPopup(passive: false), "Tray summary shows four rows and the dashboard button");
                HideMain();
                Require(!AppWindow.IsVisible && tray.IsRegistered, "Hide window while keeping the notification icon");
                if (ViewModel.Overview?.Live?.Snapshot.Source != BatterySource.Demo)
                    Require(await tray.VerifyBatteryRefreshWhileHiddenAsync(_lifetime.Token),
                        "A new Windows battery percentage reaches the taskbar icon while the main window stays hidden");
                ShowMain();
            }
            if (Environment.GetCommandLineArgs().Contains("--verify-notification"))
                Require(_tray?.Notify(T("AppTitle"), T("NotificationTestMessage"), warning: false) == true, "Native notification accepted");

            VerifyHistoryZoom();
            VerifyHistoryForecast();
            VerifyMainsHistory();
            VerifyDashboardHistoryWindow();
            VerifyDashboardPowerWindow();

            var sections = Navigation.MenuItems.Concat(Navigation.FooterMenuItems).OfType<NavigationViewItem>().ToArray();
            Require(sections.Select(item => item.Tag).SequenceEqual(
                new object[] { "Dashboard", "History", "Sessions", "CurrentSession", "Batteries", "Settings" }),
                "The sidebar opens the dashboard and current session directly");
            foreach (var item in sections)
            {
                Navigation.SelectedItem = item;
                Require(ViewModel.PageTitle == (string)item.Content && PageContent.Children.Count > 0 && !Navigation.IsBackEnabled,
                    "Main navigation and content");
                if (Equals(item.Tag, "Sessions"))
                    Require(PageContent.Children.OfType<Grid>().First().Children.OfType<ComboBox>().Count() == 2,
                        "Sessions show only the period and phase filters");
                if (Equals(item.Tag, "History") && commandLine.Contains("--verify-export"))
                    Require(PageContent.Children.OfType<DropDownButton>().Any(button => Equals(button.Content, T("ExportHistory")) &&
                        button.Flyout is MenuFlyout { Items.Count: 2 }), "History export menu");
                if (Equals(item.Tag, "Settings"))
                {
                    var updatePanel = PageContent.Children.OfType<Border>().Select(panel => panel.Child).OfType<StackPanel>()
                        .Single(panel => panel.Children.FirstOrDefault() is TextBlock heading && heading.Text == T("Updates"));
                    Require(updatePanel.Children.OfType<Button>().Any(button => Equals(button.Content, T("CheckForUpdates"))) &&
                        updatePanel.Children.OfType<HyperlinkButton>().Single().NavigateUri == GitHubUpdateChecker.ReleasesPage,
                        "Settings offers an on-demand update check and a link to GitHub releases");
                }
            }

            var versionIndex = Array.IndexOf(commandLine, "--verify-version");
            Require(PaneAppTitle.Text == T("AppTitle") && PaneVersion.Text == VersionLabel(),
                "The sidebar header displays the application name and version");
            if (versionIndex >= 0)
                Require(versionIndex < commandLine.Length - 1 &&
                    PaneVersion.Text == ViewModel.Format("Version", commandLine[versionIndex + 1]), "Sidebar release version");
            foreach (var (page, section, back) in new[]
            {
                ("Statistics", "History", "History"), ("Compare", "History", "History"),
                ("EnergyAnalysis", "History", "History"), ("Events", "History", "History"),
                ("Health", "Batteries", "Batteries"), ("PackComparison", "Batteries", "Batteries"), ("Hardware", "Batteries", "Batteries"),
                ("AdvancedSettings", "Settings", "Settings"), ("TraySettings", "Settings", "Settings"),
                ("ReportsAndBackups", "Settings", "Settings"), ("NotificationSettings", "Settings", "Settings"),
                ("RecordingSettings", "Settings", "AdvancedSettings"), ("LocalApiSettings", "Settings", "AdvancedSettings"),
                ("DeviceSettings", "Settings", "AdvancedSettings"), ("Diagnostics", "Settings", "AdvancedSettings"),
                ("About", "Settings", "AdvancedSettings")
            })
            {
                GoTo(page);
                Require(ViewModel.PageTitle == T(page) && PageContent.Children.Count > 0 && Navigation.IsBackEnabled &&
                    Equals((Navigation.SelectedItem as NavigationViewItem)?.Tag, section), $"Detail navigation for {page}");
                if (page == "About" && versionIndex >= 0)
                {
                    Require(versionIndex < commandLine.Length - 1 && PageContent.Children.OfType<TextBlock>()
                        .Any(text => text.Text == ViewModel.Format("Version", commandLine[versionIndex + 1])), "Displayed release version");
                }
                NavigationBackRequested(Navigation, null!);
                Require(ViewModel.PageTitle == T(back), $"Back from {page}");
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
            await VerifyPageLayoutAsync();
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

    private async Task VerifyPageLayoutAsync()
    {
        var scale = ThemeRoot.XamlRoot.RasterizationScale;
        var token = _lifetime.Token;
        AppWindow.Resize(new((int)(1580 * scale), (int)(660 * scale)));
        GoTo("Dashboard");
        await Task.Delay(350, token);
        Navigation.IsPaneOpen = true;
        await Task.Delay(350, token);
        Require(Navigation.IsPaneOpen, "The sidebar opens at the wide test size");
        VerifyWidth();
        var expandedWidth = PageContent.ActualWidth;

        Navigation.IsPaneOpen = false;
        await Task.Delay(350, token);
        Require(!Navigation.IsPaneOpen, "The sidebar collapses at the wide test size");
        VerifyWidth();
        Require(PageContent.ActualWidth > expandedWidth + 60,
            "The dashboard uses the space freed by collapsing the sidebar");
        VerifySummaryRow(0);

        GoTo("History");
        await Task.Delay(350, token);
        VerifyWidth();

        AppWindow.Resize(new((int)(640 * scale), (int)(480 * scale)));
        GoTo("Dashboard");
        await Task.Delay(350, token);
        VerifyWidth();
        VerifySummaryRow(1);

        void VerifyWidth()
        {
            var origin = new global::Windows.Foundation.Point(0, 0);
            var headerLeft = PageHeader.TransformToVisual(ThemeRoot).TransformPoint(origin).X;
            var contentLeft = PageContent.TransformToVisual(ThemeRoot).TransformPoint(origin).X;
            var rightGap = headerLeft + PageHeader.ActualWidth - contentLeft - PageContent.ActualWidth;
            Require(Math.Abs(headerLeft - contentLeft) <= 1 && rightGap is >= -1 and <= 24 &&
                PageContent.ActualWidth > 0 && PageScroll.HorizontalOffset == 0,
                $"Page content fits below the header (pane open: {Navigation.IsPaneOpen}, heading: {headerLeft:0.#}, " +
                $"content: {contentLeft:0.#}, right gap: {rightGap:0.#})");
        }

        void VerifySummaryRow(int row)
        {
            var summary = PageContent.Children.OfType<DashboardHeader>().Single();
            if (summary.Visibility == Visibility.Visible)
                Require(summary.FindName("Capacity") is Grid values && Grid.GetRow(values) == row,
                    "The battery summary adapts its columns to the usable page width");
        }
    }

    private async Task VerifyDashboardAsync(bool hasMeasurements)
    {
        GoTo("Dashboard", force: true);
        var overview = ViewModel.Overview!;
        var summary = PageContent.Children.OfType<DashboardHeader>().Single();
        var uptime = (TextBlock)summary.FindName("UptimeValue");
        var sessionDuration = (TextBlock)summary.FindName("SessionDurationValue");
        Require(uptime.Visibility == Visibility.Visible &&
            uptime.Text == ViewModel.Duration(overview.Live?.Machine.UptimeMilliseconds / 1000d, hoursAndMinutesOnly: true) &&
            sessionDuration.Visibility == Visibility.Visible &&
            sessionDuration.Text == ViewModel.Duration(overview.Session?.ElapsedSeconds, hoursAndMinutesOnly: true),
            "The dashboard displays Windows uptime and session duration");
        Require(ViewModel.Duration(42, hoursAndMinutesOnly: true) == ViewModel.Format("DurationHours", 0, 0) &&
            ViewModel.Duration(26 * 3600 + 17 * 60, hoursAndMinutesOnly: true) == ViewModel.Format("DurationHours", 26, 17) &&
            ViewModel.Duration(null, hoursAndMinutesOnly: true) == T("Unknown"),
            "Dashboard durations show total hours and minutes, or unknown for a missing value");

        var charts = PageContent.Children.OfType<Border>().Select(panel => panel.Child).OfType<HistoryChart>().ToArray();
        var chart = charts.Single(item => ((TextBlock)item.FindName("TitleText")).Text == T("DashboardHistoryTitle"));
        var power = charts.Single(item => ((TextBlock)item.FindName("TitleText")).Text == T("HistoryMetricPowerW"));
        var powerPlot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)power.FindName("Plot");
        if (overview.Live?.Snapshot.Total.PowerW is double watts && double.IsFinite(watts))
            Require(powerPlot.Visibility == Visibility.Visible && powerPlot.Series.Any(),
                "Live battery power is plotted on the dashboard");
        var sections = PageContent.Children.OfType<StackPanel>().Where(panel => panel.Children.FirstOrDefault() is TextBlock).ToArray();
        var energy = CardsInSection("Energy");
        var session = CardsInSection("CurrentSession");
        Require(energy.Length == 8 && energy[0] == N(overview.Live?.Snapshot.Total.PowerW, "W") &&
            energy[1] == N(overview.Session?.AverageW, "W") && energy[2] == N(Peak(overview.Session), "W"),
            "The dashboard energy section shows the current, average, and peak battery power");
        if (overview.Session is { } active)
            Require(session.SequenceEqual(new[] { SessionType(active), Date(active.StartedAt), Duration(active.ElapsedSeconds),
                N(active.StartPercent, "%"), N(SessionEnergy(active, charging: false), "Wh"),
                N(SessionEnergy(active, charging: true), "Wh") }), "The dashboard shows the six current-session values");
        else
            Require(sections.Single(panel => Heading(panel) == T("CurrentSession")).Children[2] is TextBlock
                { Visibility: Visibility.Visible } status && status.Text == T("NoCurrentSession"),
                "The dashboard indicates when there is no running session");

        var title = (TextBlock)chart.FindName("TitleText");
        var empty = (TextBlock)chart.FindName("Empty");
        Require(title.Text == T("DashboardHistoryTitle") && empty.Visibility == Visibility.Visible,
            "The dashboard includes a 12-hour battery history card with an empty state");
        Require(PageContent.Children.OfType<StackPanel>().SelectMany(panel => panel.Children.OfType<Button>())
            .Select(button => button.Content).SequenceEqual(new object[] { T("Refresh"), T("Diagnostics") }),
            "The dashboard retains its connection recovery actions");

        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await _refreshVisible!(_pageWork!.Token);
        var input = CardsInSection("Energy")[3];
        if (overview.Live?.Snapshot is { Power: PowerSource.External, Source: not BatterySource.Demo })
            Require(input == T("ProviderAvailabilityUnavailable") || input.EndsWith(" W", StringComparison.Ordinal),
                "The dashboard shows a separate input reading or indicates that the meter is unavailable");
        else if (overview.Live?.Snapshot.Power == PowerSource.Battery)
            Require(input == T("PowerSourceBattery"), "The dashboard clears adapter readings on battery");
        if (!hasMeasurements)
            return;

        var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
        var axis = plot.XAxes.Single();
        Require(plot.Visibility == Visibility.Visible && plot.Series.Any() && empty.Visibility == Visibility.Collapsed &&
            axis.MaxLimit >= before && axis.MaxLimit <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() &&
            axis.MaxLimit - axis.MinLimit is > 0 and <= 43_200_000 &&
            plot.YAxes.First().MaxLimit == 100, "The dashboard displays up to 12 hours of battery percentage");

        static string Heading(StackPanel panel) => ((TextBlock)panel.Children[0]).Text;
        string[] CardsInSection(string key) => ((Grid)sections.Single(panel => Heading(panel) == T(key)).Children[1])
            .Children.OfType<Border>().Select(card => ((TextBlock)((StackPanel)card.Child).Children[1]).Text).ToArray();
    }

    private void VerifyDashboardHistoryWindow()
    {
        var chart = new HistoryChart();
        var end = DateTimeOffset.UtcNow;
        var window = new HistoryWindow(end.AddHours(-12), end);
        var first = end.AddHours(-4);
        var point = new HistoryPoint(first, first.AddMinutes(2), 80, 78, 82, 5, false);
        var afterGap = new HistoryPoint(end.AddHours(-1), end.AddHours(-1), 44, 44, 44, 1, true);
        DrawDashboardHistory(chart, window, new([point, afterGap], [new(window.Start, first.AddHours(1), "DischargingPhase")]));
        var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
        var axis = plot.XAxes.Single();
        var readings = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.First();
        Require(axis.MinLimit == first.ToUnixTimeMilliseconds() && axis.MaxLimit == end.ToUnixTimeMilliseconds() &&
            ((TextBlock)chart.FindName("TitleText")).Text == ViewModel.Format("DashboardHistoryRangeTitle", Duration(4 * 3600)) &&
            readings.Values!.Any(value => value is null) &&
            plot.Sections.Single() is LiveChartsCore.SkiaSharpView.RectangularSection band && band.Xi == axis.MinLimit,
            "Dashboard history starts at the first recording and retains its internal gap");

        var runtimeStart = end.AddHours(-5);
        var runtime = new HistoryPoint(runtimeStart, runtimeStart, 2, 2, 2, 1, false);
        DrawDashboardHistory(chart, window, new([point], []), runtime: new([runtime], []));
        Require(plot.XAxes.Single().MinLimit == runtimeStart.ToUnixTimeMilliseconds(),
            "Dashboard history includes earlier measurements in a runtime series");
    }

    private void VerifyDashboardPowerWindow()
    {
        var savedPower = _dashboardPower.ToArray();
        var preferences = ViewModel.Preferences;
        try
        {
            _dashboardPower.Clear();
            ViewModel.Preferences = preferences with { ChartDisplay = ChartDisplay.Area };
            var now = DateTimeOffset.UtcNow;
            var snapshot = new BatterySnapshot(now, PowerSource.Battery, BatteryPresence.Present, BatterySource.WindowsBattery,
                [], new(null, null, null, null, null, DataQuality.Measured, ChargeState.Unknown), 0);
            var machine = new MachineStatus(null, null, 0, MachinePowerState.Awake);
            foreach (var (age, watts) in new (int, double?)[] { (301, -5), (10, -12), (5, null), (1, 4), (1, 4) })
                StoreDashboardPower(new(snapshot with
                {
                    CapturedAt = now.AddSeconds(-age), Total = snapshot.Total with { PowerW = watts }
                }, machine));

            var chart = new HistoryChart();
            DrawDashboardPower(chart, now, sampleSeconds: 5, connected: true);
            var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
            var series = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.Single();
            var values = series.Values!.ToArray();
            var axis = plot.XAxes.Single();
            Require(axis.MinLimit == now.AddMinutes(-5).ToUnixTimeMilliseconds() && axis.MaxLimit == now.ToUnixTimeMilliseconds() &&
                values is [{ Y: -12 }, null, { Y: 4 }] &&
                ((TextBlock)chart.FindName("Summary")).Text == ViewModel.Format("SeriesSummary", N(-4, "W"), N(-12, "W"), N(4, "W"), 2),
                "The dashboard power chart shows the last five minutes of signed readings, keeping gaps and skipping duplicate samples");
            DrawDashboardPower(chart, now, sampleSeconds: 5, connected: false);
            Require(((TextBlock)chart.FindName("Empty")).Visibility == Visibility.Visible,
                "The dashboard power chart shows an empty state while disconnected");
        }
        finally
        {
            _dashboardPower.Clear();
            foreach (var item in savedPower)
                _dashboardPower.Enqueue(item);
            ViewModel.Preferences = preferences;
        }
    }

    private void VerifyHistoryZoom()
    {
        var chart = new HistoryChart();
        var start = DateTimeOffset.UtcNow;
        var end = start.AddDays(1);
        var scope = new HistoryWindow(start, end);
        var at = start.AddHours(12);
        chart.Update(ViewModel, HistoryMetric.Percent, scope, new([new(at, at, 38, 38, 38, 1, false)],
            [new(start, at, "DischargingPhase"), new(at, end, "Gap"), new(at, null, "Session")]),
            ChartDisplay.Line, false, false, true, runtime: new([new(at, at, 2, 2, 2, 1, false)], []));
        var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
        var axis = plot.XAxes.Single();
        var legend = (RichTextBlock)chart.FindName("Legend");
        Require(plot.YAxes.Count() == 2 && plot.Series.Any(series => series.Name == T("RemainingTime")) &&
            legend.Blocks.Single() is Microsoft.UI.Xaml.Documents.Paragraph { Inlines.Count: 5 } &&
            plot.Sections.Count() == 3, "Battery and runtime series have separate axes and legend entries for series and markers");
        var initialMin = start.ToUnixTimeMilliseconds();
        var initialMax = end.ToUnixTimeMilliseconds();

        Require(!chart.TryZoomWheel(VirtualKeyModifiers.None, 120, 0) &&
            !chart.TryZoomWheel(VirtualKeyModifiers.None, -120, 0) &&
            axis.MinLimit == initialMin && axis.MaxLimit == initialMax, "Plain wheel leaves the history axis unchanged");
        Require(chart.TryZoomWheel(VirtualKeyModifiers.Control, 120, 0) &&
            axis.MinLimit > initialMin && axis.MaxLimit < initialMax, "Ctrl+wheel zooms in with a single history point");
        Require(chart.TryZoomWheel(VirtualKeyModifiers.Control, -120, 0) &&
            axis.MinLimit == initialMin && axis.MaxLimit == initialMax, "Ctrl+wheel zooms out to the selected period");
        Require(chart.TryZoomWheel(VirtualKeyModifiers.Control, -120, 0) &&
            axis.MinLimit == initialMin && axis.MaxLimit == initialMax, "Ctrl+wheel cannot zoom out beyond the selected period");
    }

    private void VerifyHistoryForecast()
    {
        var now = DateTimeOffset.UtcNow;
        var start = now.AddHours(-2);
        var recorded = now.AddSeconds(-5);
        var range = new HistoryWindow(start, now.AddSeconds(1));
        var battery = new BatteryReading("pack", BatterySource.WindowsBattery, DataQuality.Measured,
            null, null, null, false, 60, 30, 50, null, -10, null, null, null, ChargeState.Discharging, 7200);
        var snapshot = new BatterySnapshot(recorded, PowerSource.Battery, BatteryPresence.Present, battery.Source,
            [battery], new(60, 60, 100, null, -15, DataQuality.Calculated, ChargeState.Discharging), 0);
        var live = new Observation(snapshot, new(null, null, 0, MachinePowerState.Awake));
        var overview = new CollectorOverview(live, null, new(0, null, 0), new(false, 5), null, "", "");
        var forecast = HistoryRuntimeForecast.FromOverview(overview, null, now, start);
        Require(forecast is { Hours: 4 } && forecast.Start == recorded && forecast.End == recorded.AddHours(4) &&
            forecast.Remaining == forecast.End - now &&
            HistoryRuntimeForecast.FromOverview(overview, battery.Id, now, start) is { Hours: 2 },
            "The projected endpoint uses the latest system or selected battery runtime");
        Require(HistoryRuntimeForecast.FromOverview(overview, "removed", now, start) is null &&
            HistoryRuntimeForecast.FromOverview(overview, null, now.AddMinutes(1), start) is null &&
            HistoryRuntimeForecast.FromOverview(overview with
            {
                Live = live with { Snapshot = snapshot with { Power = PowerSource.External } }
            }, null, now, start) is null, "A removed battery, a stale sample or mains power suppresses the forecast");
        Require(HistoryRuntimeForecast.FromOverview(overview with
        {
            Live = live with { Snapshot = snapshot with { Total = snapshot.Total with { PowerW = null }, SystemRemainingSeconds = 3600 } }
        }, null, now, start) is { Hours: 1 }, "The system runtime is used when discharge power is unavailable");

        var chart = new HistoryChart();
        var point = new HistoryPoint(recorded, recorded, 60, 60, 60, 1, false);
        var measured = new HistorySeries([point], []);
        var summary = (TextBlock)chart.FindName("ForecastSummary");
        var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
        chart.Update(ViewModel, HistoryMetric.Percent, range, measured, ChartDisplay.Area, false, false, false,
            forecast: forecast);
        var projection = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.Last();
        var end = recorded.AddHours(4).ToUnixTimeMilliseconds();
        Require(projection.Name == T("HistoryForecast") && projection.ScalesYAt == 1 && plot.YAxes.Count() == 2 &&
            projection.Values!.First() is { Y: 4 } && projection.Values!.Last() is { Y: 0 } endpoint && endpoint.X == end &&
            plot.XAxes.Single().MaxLimit == end &&
            plot.Sections.Single() is LiveChartsCore.SkiaSharpView.RectangularSection area && area.Xj == end &&
            summary.Visibility == Visibility.Visible && summary.Text.Contains(Date(recorded.AddHours(4))) &&
            ((TextBlock)chart.FindName("Summary")).Text == ViewModel.Format("SeriesSummary", N(60, "%"), N(60, "%"), N(60, "%"), 1),
            "The forecast reaches zero on the hours axis and keeps projected points out of the measured summary");
        chart.AdjustWindow(.5, 0);
        var zoom = plot.XAxes.Single().MinLimit;
        chart.Update(ViewModel, HistoryMetric.EstimatedRuntimeHours, range, null, ChartDisplay.Line, false, false, false,
            forecast: forecast, preserveZoom: true);
        projection = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.Single();
        Require(plot.XAxes.Single().MinLimit == zoom && plot.YAxes.Count() == 1 && projection.ScalesYAt == 0,
            "The standalone runtime metric uses the primary axis and can keep the zoomed viewport");
        chart.ResetZoom();
        Require(plot.XAxes.Single().MaxLimit == end, "Reset zoom includes the full forecast");
        chart.Update(ViewModel, HistoryMetric.Percent, range, measured, ChartDisplay.Line, false, false, false);
        Require(plot.XAxes.Single().MaxLimit == range.End.ToUnixTimeMilliseconds() && !plot.Sections.Any() &&
            summary.Visibility == Visibility.Collapsed, "Clearing the forecast restores the historical axis");
    }

    private async Task VerifySessionTimelineAsync(EnergySession session, CancellationToken token)
    {
        var card = (Border)PageContent.Children[0];
        var timeline = ((StackPanel)card.Child).Children.OfType<SessionTimeline>().Single();
        var list = PageContent.Children.OfType<ListView>().Single();
        var chart = ((StackPanel)timeline.Content).Children.OfType<StackPanel>().Single();
        var track = (Canvas)chart.Children.OfType<Border>().Single().Child;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while ((list.Items.Count == 0 || track.Children.Count == 0 || track.ActualWidth == 0) && DateTimeOffset.UtcNow < deadline)
            await Task.Delay(50, token);
        Require(track.Children.Count > 0 && track.ActualWidth > 0 && list.Items.Count > 0 && list.Items.All(item =>
            item is StackPanel { Tag: Guid } row && row.Children.All(child => child is TextBlock)),
            "The collector timeline appears above a text-only session list");

        var now = DateTimeOffset.UtcNow;
        var start = now.AddHours(-4);
        var first = session with { Id = Guid.NewGuid(), StartedAt = start, EndedAt = start.AddHours(1), ElapsedSeconds = 3600 };
        var active = session with { Id = Guid.NewGuid(), StartedAt = start.AddHours(2), EndedAt = null, ElapsedSeconds = 3600 };
        var point = session with { Id = Guid.NewGuid(), StartedAt = start.AddHours(1), EndedAt = start.AddHours(1), ElapsedSeconds = 0 };
        var old = first with { Id = Guid.NewGuid(), StartedAt = now.AddHours(-16), EndedAt = now.AddHours(-14) };
        var listCount = list.Items.Count;
        timeline.Update([active, point, first, old], now);
        var bars = track.Children.OfType<Border>().ToArray();
        var width = track.ActualWidth;
        Require(bars[0].Visibility == Visibility.Collapsed && Canvas.GetLeft(bars[1]) == 0 &&
            Math.Abs(bars[1].Width - width / 4) < 1 && bars[2].Width >= 3 &&
            Math.Abs(Canvas.GetLeft(bars[3]) - width / 2) < 1 && Math.Abs(bars[3].Width - width / 4) < 1,
            "The timeline trims leading empty hours, retains internal gaps and marks zero-length sessions");
        timeline.Advance(now, active with { ElapsedSeconds = 7200 });
        Require(Math.Abs(Canvas.GetLeft(bars[3]) - width / 2) < 1 && Math.Abs(bars[3].Width - width / 2) < 1 &&
            list.Items.Count == listCount, "The active session extends on the timeline without reloading the list");

        var crossing = old with { EndedAt = now.AddHours(-10) };
        timeline.Update([active, crossing], now);
        var clipped = (Border)track.Children[0];
        Require(Canvas.GetLeft(clipped) == 0 && Math.Abs(clipped.Width - width / 6) < 1,
            "Sessions crossing the 12-hour boundary are clipped to that boundary");
        timeline.Update([old], now);
        Require(chart.Visibility == Visibility.Collapsed && list.Items.Count == listCount,
            "The empty timeline keeps the session list available");

        var off = crossing with { Machine = MachinePowerState.Off, StartPercent = 13.53, EndPercent = 22.05,
            StartWh = 5.67, EndWh = 9.24, ChargedWh = 3.57, CoveredSeconds = 0,
            Quality = DataQuality.Reconstructed | DataQuality.Partial };
        timeline.Update([off], now);
        var tooltip = ToolTipService.GetToolTip((Border)track.Children[0]) as string;
        var line = ((TextBlock)SessionListItem(off).Children[2]).Text;
        Require(line.Contains("+" + N(8.52, T("PercentagePoints")), StringComparison.Ordinal) &&
            line.Contains("+" + N(3.57, "Wh"), StringComparison.Ordinal) && tooltip?.Contains(line, StringComparison.Ordinal) == true,
            "The shutdown row and tooltip show the same signed net battery change");
        Require(ViewModel.ShutdownChange(off with { EndPercent = 10, EndWh = 4 }).Contains("-" + N(1.67, "Wh"), StringComparison.Ordinal) &&
            !SessionEnergy(off with { EndWh = null }, charging: true).HasValue,
            "Shutdown losses are negative and missing energy remains unknown");
    }

    private void VerifyMainsHistory()
    {
        var chart = new HistoryChart();
        var start = DateTimeOffset.UtcNow;
        var end = start.AddHours(1);
        var full = start.AddMinutes(55);
        var chargeStart = start.AddMinutes(10);
        var points = Enumerable.Range(0, 4).Select(index =>
        {
            var at = chargeStart.AddMinutes(index);
            var percent = 28 + index;
            return new HistoryPoint(at, at, percent, percent, percent, 1, false);
        }).Append(new(full, full, 100, 100, 100, 1, true)).ToArray();
        chart.Update(ViewModel, HistoryMetric.Percent, new(start, end),
            new(points, [new(chargeStart, full, "ChargingPhase"), new(full, end, "MainsPhase")]),
            ChartDisplay.Area, false, false, true, compact: true,
            chargingTime: new([new(chargeStart, chargeStart, 2, 2, 2, 1, false)], []));
        var plot = (LiveChartsCore.SkiaSharpView.WinUI.CartesianChart)chart.FindName("Plot");
        var batteryLevel = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.First();
        var charge = (LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.ObservablePoint?>)plot.Series.Last();
        var legend = (RichTextBlock)chart.FindName("Legend");
        Require(batteryLevel.GeometrySize > 0 && batteryLevel.Values!.Last()?.Y == 100 &&
            charge.Name == T("ChargingTime") && charge.ScalesYAt == 1 && plot.YAxes.Count() == 2 &&
            plot.Sections.Count() == 2 && legend.Blocks.Single() is Microsoft.UI.Xaml.Documents.Paragraph { Inlines.Count: 4 },
            "The compact chart shows an isolated full-charge reading, charging estimate and both power phases");
    }

    private async Task VerifyHistoryExportAsync(BatteryHistory.Domain.EnergySession session, CancellationToken token)
    {
        var root = Path.Combine(_companions.Paths.Logs, "export-verification");
        Directory.CreateDirectory(root);
        var now = DateTimeOffset.UtcNow;
        foreach (var (name, request) in new (string, HistoryExportRequest)[]
        {
            ("all", new(CollectorProtocol.Version)),
            ("period", new(CollectorProtocol.Version, session.StartedAt, now.AddSeconds(1))),
            ("session", new(CollectorProtocol.Version, SessionId: session.Id))
        })
        {
            var file = Path.Combine(root, name + ".csv");
            var rows = await WriteHistoryExportAsync(request, file, token);
            var content = await File.ReadAllLinesAsync(file, token);
            Require(rows > 0 && rows == content.Length - 1 && content[0].StartsWith("timestamp_utc,", StringComparison.Ordinal),
                $"CSV history export ({name})");
        }

        var existing = Path.Combine(root, "existing.csv");
        await File.WriteAllTextAsync(existing, "existing", token);
        var empty = await WriteHistoryExportAsync(new(CollectorProtocol.Version, now.AddDays(1), now.AddDays(2)), existing, token);
        Require(empty == 0 && await File.ReadAllTextAsync(existing, token) == "existing" &&
            !Directory.EnumerateFiles(root, "*.tmp").Any(), "Empty export preserves an existing CSV");
        Log.Information("Battery history CSV export verification passed");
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

    private async Task VerifyRecordingAsync(CancellationToken token)
    {
        var existing = ViewModel.Overview!.Recording;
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

    private static void Require(bool expected, string check)
    {
        if (!expected)
            throw new InvalidOperationException(check);
    }
}
