using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private static readonly TimeSpan DashboardPowerWindow = TimeSpan.FromMinutes(5);
    private readonly Queue<(DateTimeOffset At, double? Watts)> _dashboardPower = new();

    private void BuildDashboard()
    {
        var summary = new DashboardHeader();
        var history = new HistoryChart { Height = 220 };
        var power = new HistoryChart { Height = 255 };
        var (energyCards, energy) = DashboardCards("HistoryMetricPowerW", "Average", "Peak", "InputPower",
            "RemainingTime", "ChargingTime", "Health", "HistoryMetricWear");
        var inputHint = Text("", secondary: true);
        var (sessionCards, sessionValues) = DashboardCards("SessionType", "Started", "Duration", "StartPercent",
            "HistoryMetricDischargedWh", "HistoryMetricChargedWh");
        var sessionStatus = Text("", secondary: true);
        var retry = Button(T("Refresh"), async (_, _) => await PollAsync());
        var diagnostics = PageButton("Diagnostics");
        var recovery = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { retry, diagnostics } };
        PageContent.Children.Add(summary);
        PageContent.Children.Add(recovery);
        PageContent.Children.Add(Panel(history));
        PageContent.Children.Add(Text(T("DashboardPowerWindow"), secondary: true));
        PageContent.Children.Add(Panel(power));
        PageContent.Children.Add(Section(T("Energy"), energyCards, inputHint));
        PageContent.Children.Add(Section(T("CurrentSession"), sessionCards, sessionStatus));

        var openedAt = DateTimeOffset.UtcNow;
        DrawDashboardHistory(history, new(openedAt.AddHours(-12), openedAt), null);
        var lastRefresh = DateTimeOffset.MinValue;
        var lastInputRead = DateTimeOffset.MinValue;
        double? inputWatts = null;
        void DrawInput(BatterySnapshot? snapshot)
        {
            if (snapshot is not { Power: PowerSource.External, Source: not BatterySource.Demo })
            {
                lastInputRead = DateTimeOffset.MinValue;
                inputWatts = null;
                energy[3].Text = snapshot?.Power == PowerSource.Battery ? T("PowerSourceBattery") : T("Unknown");
                inputHint.Visibility = Visibility.Collapsed;
                return;
            }
            energy[3].Text = inputWatts.HasValue ? N(inputWatts, "W")
                : T(lastInputRead == DateTimeOffset.MinValue ? "ProviderAvailabilityPending" : "ProviderAvailabilityUnavailable");
            inputHint.Text = T(inputWatts.HasValue ? "InputPowerHint" : "InputPowerUnavailable");
            inputHint.Visibility = lastInputRead == DateTimeOffset.MinValue ? Visibility.Collapsed : Visibility.Visible;
        }

        async Task RefreshHistory(CancellationToken token)
        {
            var now = DateTimeOffset.UtcNow;
            if (ViewModel.Overview?.Live?.Snapshot is { Power: PowerSource.External, Source: not BatterySource.Demo } snapshot &&
                (now < lastInputRead || now - lastInputRead >= TimeSpan.FromSeconds(inputWatts.HasValue ? 5 : 60)))
            {
                var watts = await Task.Run(() => WindowsInputPower.ReadAsync(token), token);
                token.ThrowIfCancellationRequested();
                if (ViewModel.ConnectionError is null && ViewModel.Overview?.Live?.Snapshot == snapshot)
                {
                    inputWatts = watts;
                    lastInputRead = now;
                    DrawInput(snapshot);
                }
            }
            if (now >= lastRefresh && now - lastRefresh < TimeSpan.FromMinutes(1))
                return;
            var range = new HistoryWindow(now.AddHours(-12), now);
            var series = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
            var runtime = await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedRuntimeHours, null, token);
            var chargingTime = await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedChargingHours, null, token);
            token.ThrowIfCancellationRequested();
            DrawDashboardHistory(history, range, series, runtime, chargingTime);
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
            recovery.Visibility = frame is null || offline ? Visibility.Visible : Visibility.Collapsed;
            diagnostics.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;

            var live = offline ? null : overview?.Live;
            StoreDashboardPower(live);
            DrawDashboardPower(power, DateTimeOffset.UtcNow, overview?.Recording.SampleSeconds ?? 5, live is not null);
            var total = live?.Snapshot.Total;
            var session = live is null ? null : overview?.Session;
            var health = BatteryMath.Health(total?.FullWh, total?.DesignWh);
            energy[0].Text = N(total?.PowerW, "W");
            energy[1].Text = N(session?.AverageW, "W");
            energy[2].Text = N(Peak(session), "W");
            DrawInput(live?.Snapshot);
            energy[4].Text = Duration(total?.RemainingSeconds ?? live?.Snapshot.SystemRemainingSeconds);
            energy[5].Text = Duration(total?.ChargingSeconds);
            energy[6].Text = N(health, "%");
            energy[7].Text = N(health is double percent ? Math.Max(0, 100 - percent) : null, "%");
            sessionCards.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
            sessionStatus.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
            if (session is null)
                sessionStatus.Text = T(live is null ? "WaitingForCollector" : "NoCurrentSession");
            else
            {
                sessionValues[0].Text = SessionType(session);
                sessionValues[1].Text = Date(session.StartedAt);
                sessionValues[2].Text = Duration(session.ElapsedSeconds);
                sessionValues[3].Text = N(session.StartPercent, "%");
                sessionValues[4].Text = N(SessionEnergy(session, charging: false), "Wh");
                sessionValues[5].Text = N(SessionEnergy(session, charging: true), "Wh");
            }
        };
        _renderLive();
        if (!_smokeTest && _showing && ViewModel.Overview is not null && ViewModel.ConnectionError is null)
            _ = QueryAsync(RefreshHistory, _pageWork!.Token, showProgress: false);
    }

    private void DrawDashboardHistory(HistoryChart chart, HistoryWindow range, HistorySeries? series,
        HistorySeries? runtime = null, HistorySeries? chargingTime = null)
    {
        var first = (series?.Points ?? []).Concat(runtime?.Points ?? []).Concat(chargingTime?.Points ?? [])
            .Select(point => point.Start).Where(start => start < range.End)
            .DefaultIfEmpty(range.Start).Min();
        var title = T("DashboardHistoryTitle");
        if (first > range.Start)
        {
            range = range with { Start = first };
            title = ViewModel.Format("DashboardHistoryRangeTitle", Duration(Math.Ceiling((range.End - first).TotalSeconds)));
        }
        chart.Update(ViewModel, HistoryMetric.Percent, range, series, ChartDisplay.Area, minimum: false,
            maximum: false, markers: true, compact: true, title: title, runtime: runtime, chargingTime: chargingTime);
    }

    private (Grid Cards, TextBlock[] Values) DashboardCards(params string[] labels)
    {
        var values = labels.Select(_ => Text("", "BodyStrongTextBlockStyle")).ToArray();
        return (Wrap(labels.Select((label, index) => MakeCard(T(label), values[index])).ToArray()), values);
    }

    private void StoreDashboardPower(Observation? live)
    {
        if (live is null)
            return;
        var at = live.Utc;
        if (_dashboardPower.Count > 0 && _dashboardPower.Last().At > at)
            _dashboardPower.Clear();
        if (_dashboardPower.Count == 0 || _dashboardPower.Last().At != at)
        {
            var watts = live is { IncludeSample: true, Machine.State: MachinePowerState.Awake }
                ? live.Snapshot.Total.PowerW : null;
            _dashboardPower.Enqueue((at, watts));
        }
        while (_dashboardPower.Count > 301 || _dashboardPower.TryPeek(out var oldest) && at - oldest.At > DashboardPowerWindow)
            _dashboardPower.Dequeue();
    }

    private void DrawDashboardPower(HistoryChart chart, DateTimeOffset now, int sampleSeconds, bool connected)
    {
        var range = new HistoryWindow(now - DashboardPowerWindow, now);
        var points = new List<HistoryPoint>();
        if (connected)
        {
            var breakBefore = false;
            var maximumGap = TimeSpan.FromSeconds(Math.Max(15, 2 * sampleSeconds));
            foreach (var (at, power) in _dashboardPower)
            {
                if (at < range.Start || at > range.End)
                    continue;
                if (power is not double watts || !double.IsFinite(watts))
                {
                    breakBefore = true;
                    continue;
                }
                var gap = points.Count > 0 && (breakBefore || at - points[^1].At > maximumGap);
                points.Add(new(at, at, watts, watts, watts, 1, gap));
                breakBefore = false;
            }
        }
        chart.Update(ViewModel, HistoryMetric.PowerW, range, new([.. points], []),
            ViewModel.Preferences.ChartDisplay, minimum: false, maximum: false, markers: false);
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
        PageContent.Children.Add(Text(VersionLabel()));
    }

    private string SessionType(EnergySession item) => SessionType(item.GetPhase());

    private string SessionType(SessionPhase phase) => T(phase switch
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
        value is not null && value.HasEnergy()
            ? charging ? value.ChargedWh : value.DischargedWh : null;
}
