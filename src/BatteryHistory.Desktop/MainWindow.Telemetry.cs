using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private readonly Queue<BatterySnapshot> _liveFrames = new();

    private void BuildLivePage(bool dashboard)
    {
        var header = new DashboardHeader();
        var telemetry = new StackPanel { Spacing = 14 };
        var hardware = new StackPanel { Spacing = 8 };
        var chart = new HistoryChart { Height = 255 };
        PageContent.Children.Add(header);
        PageContent.Children.Add(Panel(chart));
        PageContent.Children.Add(hardware);
        PageContent.Children.Add(telemetry);
        var chartMetric = dashboard ? HistoryMetric.Percent : HistoryMetric.PowerW;
        var lastChart = (DateTimeOffset?)null;
        var chartUsesHistory = false;
        var work = _pageWork!.Token;

        if (dashboard)
        {
            _refreshVisible = async token =>
            {
                if (ViewModel.Overview?.Live?.Utc == lastChart)
                    return;
                var now = DateTimeOffset.UtcNow;
                var range = HistoryWindow.Resolve(3, now, ViewModel.Catalog);
                var series = await ViewModel.SeriesAsync(range, chartMetric, null, token);
                token.ThrowIfCancellationRequested();
                lastChart = ViewModel.Overview?.Live?.Utc;
                chartUsesHistory = series.Points.Length > 0;
                if (chartUsesHistory)
                {
                    if (series.Points[0].Start > range.Start.AddMinutes(2))
                        range = range with { Start = DateTimeOffset.Compare(series.Points[0].Start, now.AddMinutes(-5)) < 0
                            ? series.Points[0].Start : now.AddMinutes(-5) };
                    chart.Update(ViewModel, chartMetric, range, series, ViewModel.Preferences.ChartDisplay, false, false, true);
                }
            };
        }
        else
        {
            PageContent.Children.Insert(1, Text(T("LiveWindow"), secondary: true));
        }
        var loadHistory = _refreshVisible;
        var lastHardware = DateTimeOffset.MinValue;
        _refreshVisible = async token =>
        {
            if (loadHistory is not null)
                await loadHistory(token);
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
            if (!chartUsesHistory || !dashboard)
            {
                var since = DateTimeOffset.UtcNow.AddMinutes(-5);
                var range = new HistoryWindow(since, DateTimeOffset.UtcNow.AddSeconds(1));
                var points = _liveFrames.Select(sample =>
                    {
                        var value = dashboard ? sample.Total.Percent : sample.Total.PowerW;
                        return value is double number ? new HistoryPoint(sample.CapturedAt, sample.CapturedAt,
                            number, number, number, 1, false) : null;
                    }).OfType<HistoryPoint>().ToArray();
                var series = new HistorySeries(points, []);
                chart.Update(ViewModel, chartMetric, range, series, ViewModel.Preferences.ChartDisplay,
                    minimum: false, maximum: false, markers: false);
            }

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
        PageContent.Children.Add(Text(ViewModel.Format("Version", typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0")));
    }

    private string SessionType(EnergySession item) => item.Machine != MachinePowerState.Awake
        ? ViewModel.EnumText(item.Machine) : ViewModel.EnumText(item.Charge);

    private static double? SessionEnergy(EnergySession? value, bool charging) =>
        value is not null && (value.CoveredSeconds > 0 || value.Quality.HasFlag(DataQuality.Reconstructed))
            ? charging ? value.ChargedWh : value.DischargedWh : null;
}
