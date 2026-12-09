using System.Reflection;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private readonly Queue<BatterySnapshot> _liveFrames = new();

    private void BuildDashboard()
    {
        var summary = new DashboardHeader();
        var history = new HistoryChart { Height = 220 };
        var historyTitle = T("DashboardHistoryTitle");
        var details = PageButton("Live");
        var retry = Button(T("Refresh"), async (_, _) => await PollAsync());
        var diagnostics = PageButton("Diagnostics");
        var session = Button(T("OpenSession"), (_, _) =>
        {
            if (ViewModel.Overview?.Session is { } current)
                OpenSession(current.Id);
        });
        PageContent.Children.Add(summary);
        PageContent.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { details, session, retry, diagnostics } });
        PageContent.Children.Add(Panel(history));

        void DrawHistory(HistoryWindow range, HistorySeries? series, HistorySeries? runtime = null, HistorySeries? chargingTime = null) =>
            history.Update(ViewModel, HistoryMetric.Percent, range, series, ChartDisplay.Area,
                minimum: false, maximum: false, markers: true, compact: true, title: historyTitle, runtime: runtime,
                chargingTime: chargingTime);

        var openedAt = DateTimeOffset.UtcNow;
        DrawHistory(new(openedAt.AddHours(-12), openedAt), null);
        var lastRefresh = DateTimeOffset.MinValue;
        async Task RefreshHistory(CancellationToken token)
        {
            var now = DateTimeOffset.UtcNow;
            if (now >= lastRefresh && now - lastRefresh < TimeSpan.FromMinutes(1))
                return;
            var range = new HistoryWindow(now.AddHours(-12), now);
            var series = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
            var runtime = await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedRuntimeHours, null, token);
            var chargingTime = await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedChargingHours, null, token);
            token.ThrowIfCancellationRequested();
            DrawHistory(range, series, runtime, chargingTime);
            lastRefresh = now;
        }
        _refreshVisible = RefreshHistory;

        _renderLive = () =>
        {
            var overview = ViewModel.Overview;
            var frame = overview?.Live?.Snapshot;
            var offline = ViewModel.ConnectionError is not null;
            summary.UpdateSummary(ViewModel, overview?.Live, overview?.Session);
            summary.Visibility = frame is null ? Visibility.Collapsed : Visibility.Visible;
            details.Visibility = frame is null ? Visibility.Collapsed : Visibility.Visible;
            session.Visibility = overview?.Session is null || offline ? Visibility.Collapsed : Visibility.Visible;
            retry.Visibility = frame is null || offline ? Visibility.Visible : Visibility.Collapsed;
            diagnostics.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;
        };
        _renderLive();
        if (!_smokeTest && _showing && ViewModel.Overview is not null && ViewModel.ConnectionError is null)
            _ = QueryAsync(RefreshHistory, _pageWork!.Token, showProgress: false);
    }

    private void BuildLivePage()
    {
        var header = new DashboardHeader();
        var telemetry = new StackPanel { Spacing = 14 };
        var hardware = new StackPanel { Spacing = 8 };
        var chart = new HistoryChart { Height = 255 };
        PageContent.Children.Add(header);
        PageContent.Children.Add(Panel(chart));
        PageContent.Children.Add(hardware);
        PageContent.Children.Add(telemetry);
        const HistoryMetric chartMetric = HistoryMetric.PowerW;
        var work = _pageWork!.Token;
        PageContent.Children.Insert(1, Text(T("LiveWindow"), secondary: true));

        var lastHardware = DateTimeOffset.MinValue;
        _refreshVisible = async token =>
        {
            var now = DateTimeOffset.UtcNow;
            if (now - lastHardware < TimeSpan.FromSeconds(15))
                return;
            await ViewModel.ReadHardwareAsync(token);
            token.ThrowIfCancellationRequested();
            lastHardware = now;
            hardware.Children.Clear();
            hardware.Children.Add(Section(T("Hardware"), Cards(
                (ViewModel.EnumText(HardwareMetric.CpuUsage), HardwareSummary(HardwareProvider.Cpu, HardwareMetric.CpuUsage)),
                (ViewModel.EnumText(HardwareMetric.GpuUsage), HardwareSummary(HardwareProvider.Gpu, HardwareMetric.GpuUsage)),
                (ViewModel.EnumText(HardwareMetric.RamUsage), HardwareSummary(HardwareProvider.Ram, HardwareMetric.RamUsage)),
                (ViewModel.EnumText(HardwareMetric.DisplayRefresh), HardwareSummary(HardwareProvider.Display, HardwareMetric.DisplayRefresh))),
                Button(T("EnergyAnalysis"), (_, _) => GoTo("EnergyAnalysis"))));
        };

        _renderLive = () =>
        {
            var overview = ViewModel.Overview;
            var frame = overview?.Live?.Snapshot;
            var session = overview?.Session;
            header.Update(ViewModel, frame);
            StoreLiveFrame(frame);
            var total = frame?.Total;
            var health = BatteryMath.Health(total?.FullWh, total?.DesignWh);
            var machine = overview?.Live?.Machine;
            var power = total?.PowerW;
            var range = new HistoryWindow(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddSeconds(1));
            var points = _liveFrames.Select(sample => sample.Total.PowerW is double watts
                ? new HistoryPoint(sample.CapturedAt, sample.CapturedAt, watts, watts, watts, 1, false) : null)
                .OfType<HistoryPoint>().ToArray();
            chart.Update(ViewModel, chartMetric, range, new(points, []), ViewModel.Preferences.ChartDisplay,
                minimum: false, maximum: false, markers: false);

            telemetry.Children.Clear();
            if (frame is null)
            {
                telemetry.Children.Add(Text(T("WaitingForCollector"), secondary: true));
                return;
            }

            telemetry.Children.Add(Section(T("Energy"), Cards(
                (T("HistoryMetricPowerW"), N(power, "W")),
                (T("Average"), N(session?.AverageW, "W")), (T("Peak"), N(Peak(session), "W")),
                (T("RemainingTime"), Duration(total?.RemainingSeconds ?? frame.SystemRemainingSeconds)),
                (T("ChargingTime"), Duration(total?.ChargingSeconds)),
                (T("Health"), N(health, "%")), (T("HistoryMetricWear"), N(health is double h ? Math.Max(0, 100 - h) : null, "%")))));
            var current = Section(T("CurrentSession"));
            if (session is not null)
            {
                current.Children.Add(Cards((T("SessionType"), SessionType(session)), (T("Started"), Date(session.StartedAt)),
                    (T("Duration"), Duration(session.ElapsedSeconds)), (T("StartPercent"), N(session.StartPercent, "%")),
                    (T("HistoryMetricDischargedWh"), N(SessionEnergy(session, charging: false), "Wh")),
                    (T("HistoryMetricChargedWh"), N(SessionEnergy(session, charging: true), "Wh"))));
                current.Children.Add(Button(T("OpenSession"), (_, _) => OpenSession(session.Id)));
            }
            else
                current.Children.Add(Text(T("NoCurrentSession")));
            telemetry.Children.Add(current);
            telemetry.Children.Add(Section(T("System"), Cards((T("Boot"), Date(machine?.BootAt)),
                (T("Uptime"), Duration(machine?.UptimeMilliseconds / 1000d)), (T("Source"), ViewModel.EnumText(frame.Source)),
                (T("Quality"), ViewModel.Quality(frame.Total.Quality)))));
            var batterySection = Section(ViewModel.Format("BatteryCount", frame.Batteries.Length));
            foreach (var battery in frame.Batteries)
                batterySection.Children.Add(RenderBattery(battery));
            telemetry.Children.Add(batterySection);
        };

        _renderLive();
        if (!_smokeTest && ViewModel.Overview is not null)
            _ = QueryAsync(_refreshVisible!, work, showProgress: false);
    }

    private void StoreLiveFrame(BatterySnapshot? frame)
    {
        if (frame is null)
            return;
        if (_liveFrames.Count > 0 && _liveFrames.Last().CapturedAt > frame.CapturedAt)
            _liveFrames.Clear();
        if (_liveFrames.Count == 0 || _liveFrames.Last().CapturedAt != frame.CapturedAt)
            _liveFrames.Enqueue(frame);
        while (_liveFrames.Count > 72 || _liveFrames.TryPeek(out var oldest) &&
            frame.CapturedAt - oldest.CapturedAt > TimeSpan.FromMinutes(5))
            _liveFrames.Dequeue();
    }

    private Border RenderBattery(BatteryReading battery)
    {
        var metadata = string.Join(" · ", new[] { battery.Chemistry, ViewModel.EnumText(battery.Source), ViewModel.Quality(battery.Quality) }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        return Panel(Section(ViewModel.BatteryName(battery.Manufacturer, battery.Model), Text(metadata, secondary: true), Cards(
            (T("TotalCharge"), N(battery.Percent, "%")), (T("HistoryMetricRemainingWh"), N(battery.RemainingWh, "Wh")),
            (T("HistoryMetricPowerW"), N(battery.PowerW, "W")), (T("HistoryMetricVoltageV"), N(battery.VoltageV, "V")),
            (T("HistoryMetricCurrentA"), N(battery.CurrentA, "A")), (T("HistoryMetricTemperatureC"), N(battery.TemperatureC, "°C")),
            (T("Cycles"), N(battery.CycleCount)), (T("DesignWh"), N(battery.DesignWh, "Wh")),
            (T("HistoryMetricFullWh"), N(battery.FullWh, "Wh")), (T("Health"), N(battery.HealthPercent, "%")),
            (T("HistoryMetricWear"), N(battery.WearPercent, "%")), (T("ChargingTime"), Duration(battery.ChargingSeconds)),
            (T("RemainingTime"), Duration(battery.RemainingSeconds))),
            Text(battery.RelativeUnits ? T("RelativeUnits") : ViewModel.EnumText(battery.Charge), secondary: true)));
    }

    private void BuildBatteries()
    {
        var live = Section(T("ConnectedBatteries"));
        var known = Section(T("KnownBatteries"));
        PageContent.Children.Add(live);
        PageContent.Children.Add(known);
        _renderLive = () =>
        {
            while (live.Children.Count > 1)
                live.Children.RemoveAt(1);
            var current = ViewModel.Overview?.Live?.Snapshot;
            if (current?.Batteries.Length is not > 0)
                live.Children.Add(Text(T(current?.Presence == BatteryPresence.Absent ? "NoBattery" : "NoMeasurements")));
            foreach (var battery in current?.Batteries ?? [])
                live.Children.Add(RenderBattery(battery));
        };
        _renderLive();
        var pageToken = _pageWork!.Token;
        async Task Load(CancellationToken token)
        {
            await ViewModel.RefreshCatalogAsync(token);
            token.ThrowIfCancellationRequested();
            while (known.Children.Count > 1)
                known.Children.RemoveAt(1);
            foreach (var battery in ViewModel.Catalog?.Batteries ?? [])
            {
                known.Children.Add(Panel(Section(ViewModel.BatteryName(battery), Text(battery.Chemistry ?? T("Unknown")),
                    Text(ViewModel.Format("BatteryDates", Date(battery.FirstSeen), Date(battery.LastSeen)), secondary: true),
                    Button(T("OpenHealth"), (_, _) =>
                    {
                        GoTo("Health");
                        _selectBattery?.Invoke(battery.Id);
                    }))));
            }
            if (known.Children.Count == 1)
                known.Children.Add(Text(T("NoMeasurements")));
        }
        PageContent.Children.Add(Button(T("Refresh"), async (_, _) => await QueryAsync(Load, pageToken)));
        _ = QueryAsync(Load, pageToken);
    }

    private void BuildDiagnostics()
    {
        var data = new StackPanel { Spacing = 12 };
        PageContent.Children.Add(Button(T("Refresh"), async (_, _) => await PollAsync()));
        PageContent.Children.Add(data);
        _renderLive = () =>
        {
            var overview = ViewModel.Overview;
            data.Children.Clear();
            data.Children.Add(Cards((T("Collector"), ViewModel.StatusText),
                (T("Heartbeat"), Date(overview?.Database.LastHeartbeat)), (T("Samples"), N(overview?.Database.Samples)),
                (T("Schema"), N(overview?.Database.SchemaVersion)), (T("Unavailable"), N(overview?.Live?.Snapshot.UnavailableInterfaces))));
            if (ViewModel.ConnectionError is string error)
                data.Children.Add(Text(error, secondary: true));
            if (overview?.WriteError is string writeError)
                data.Children.Add(Text(writeError, secondary: true));
            if (overview is not null)
                data.Children.Add(Section(T("Paths"), Text(overview.DataDirectory), Text(overview.LogDirectory)));
            data.Children.Add(Text(T("DiagnosticsBody"), secondary: true));
        };
        _renderLive();
    }

    private void BuildAbout()
    {
        PageContent.Children.Add(Section(T("AppTitle"), Text(T("AboutBody")), Text(T("PrivacyBody"), secondary: true)));
        var assembly = typeof(MainWindow).Assembly;
        var buildVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = buildVersion?.Split('+', 2)[0] ?? assembly.GetName().Version?.ToString(3) ?? T("Unknown");
        PageContent.Children.Add(Text(ViewModel.Format("Version", version)));
    }

    private string SessionType(EnergySession item) => T(item.GetPhase() switch
    {
        SessionPhase.OnBattery => "PowerSourceBattery",
        SessionPhase.Charging => "SessionKindCharging",
        SessionPhase.OnMains => "PowerSourceExternal",
        SessionPhase.Sleeping => "MachinePowerStateSleeping",
        SessionPhase.ModernStandby => "MachinePowerStateModernStandby",
        SessionPhase.Hibernate => "MachinePowerStateHibernate",
        SessionPhase.Off => "MachinePowerStateOff",
        SessionPhase.Awake => "MachinePowerStateAwake",
        _ => "Unknown"
    });

    private static double? SessionEnergy(EnergySession? value, bool charging) =>
        value is not null && (value.CoveredSeconds > 0 || value.Quality.HasFlag(DataQuality.Reconstructed))
            ? charging ? value.ChargedWh : value.DischargedWh : null;
}
