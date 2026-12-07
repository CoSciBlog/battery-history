using System.Globalization;
using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private static readonly string[] CalendarPresets =
        ["Today", "Yesterday", "ThisWeek", "LastWeek", "ThisMonth", "LastMonth", "ThisYear", "Custom"];

    private void BuildAnalysisPage(bool statistics)
    {
        var period = Picker(T("Period"), CalendarPresets.Select(T), statistics ? 0 : 2);
        var (custom, fromText, toText) = CustomDates();
        var body = new StackPanel { Spacing = 14 };
        var work = _pageWork!.Token;
        async Task Load(CancellationToken token)
        {
            if (!ReadCalendarWindow(period, fromText, toText, out var dates))
                return;
            if (statistics)
            {
                var stats = await ViewModel.RequestAsync<PeriodStatistics>(new(CollectorProtocol.Version,
                    CollectorOperation.HistoricalStatistics, dates.Start, dates.End), token);
                var health = await ViewModel.SeriesAsync(dates, HistoryMetric.Health, null, token);
                token.ThrowIfCancellationRequested();
                body.Children.Clear();
                body.Children.Add(Section(T("UsageTime"), Cards((T("ActiveTime"), Duration(stats.ActiveSeconds)),
                    (T("PowerSourceBattery"), Duration(stats.BatterySeconds)), (T("PowerSourceExternal"), Duration(stats.ExternalSeconds)),
                    (T("ChargeTime"), Duration(stats.ChargeSeconds)), (T("StandbyTime"), Duration(stats.StandbySeconds)))));
                body.Children.Add(Section(T("Energy"), Cards(
                    (T("HistoryMetricDischargedWh"), N(stats.DischargedWh, "Wh")), (T("HistoryMetricChargedWh"), N(stats.ChargedWh, "Wh")),
                    (T("AverageDischarge"), N(stats.AverageDischargeW, "W")), (T("PeakDischarge"), N(stats.PeakDischargeW, "W")),
                    (T("AverageCharge"), N(stats.AverageChargeW, "W")), (T("PeakCharge"), N(stats.PeakChargeW, "W")),
                    (T("AverageRuntime"), Duration(stats.AverageRuntimeSeconds)), (T("LongestRuntime"), Duration(stats.LongestRuntimeSeconds)),
                    (T("ChargeSessions"), N(stats.Charges)), (T("DischargeSessions"), N(stats.Discharges)),
                    (T("StandbyRate"), N(stats.StandbyWhPerHour, "Wh/h")))));
                body.Children.Add(Section(T("Health"), Cards((T("Cycles"), N(stats.FirmwareCycles)),
                    (T("EquivalentCycles"), N(stats.EquivalentCycles)), (T("FirstHealth"), N(stats.FirstHealth, "%")),
                    (T("LastHealth"), N(stats.LastHealth, "%")))));
                body.Children.Add(Text(ViewModel.Format("StatisticsCoverage", stats.Incomplete, stats.Comparable), secondary: true));
                var chart = new HistoryChart { Height = 290 };
                body.Children.Add(Panel(chart));
                chart.Update(ViewModel, HistoryMetric.Health, dates, health, ViewModel.Preferences.ChartDisplay, false, false, true);
            }
            else
            {
                var future = await ViewModel.RequestAsync<ForecastReport>(new(CollectorProtocol.Version, CollectorOperation.Forecasts), token);
                var clues = await ViewModel.RequestAsync<EnergyInsights>(new(CollectorProtocol.Version, CollectorOperation.EnergyInsights,
                    dates.Start, dates.End), token);
                token.ThrowIfCancellationRequested();
                body.Children.Clear();
                body.Children.Add(BuildForecast(future));
                var findings = Section(T("Insights"), Text(ViewModel.Format("ComparedCount", clues.ComparedSessions), secondary: true),
                    Text(T("InsightsCaution"), secondary: true));
                foreach (var row in clues.Items)
                    findings.Children.Add(Panel(Text(InsightText(row))));
                if (clues.Items.Length == 0)
                    findings.Children.Add(Text(T("NoInsights")));
                body.Children.Add(findings);
            }
        }

        period.SelectionChanged += async (_, _) =>
        {
            custom.Visibility = period.SelectedIndex == CalendarPresets.Length - 1 ? Visibility.Visible : Visibility.Collapsed;
            if (period.SelectedIndex != CalendarPresets.Length - 1)
                await QueryAsync(Load, work);
        };
        PageContent.Children.Add(Wrap(period, Button(T("Refresh"), async (_, _) => await QueryAsync(Load, work))));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(body);
        if (!_smokeTest)
            _ = QueryAsync(Load, work);
    }

    private StackPanel BuildForecast(ForecastReport report)
    {
        var forecast = Section(T("Forecast"), Text(ViewModel.Format("ForecastReserve", report.ReservePercent), secondary: true));
        var entries = report.Estimates.AsEnumerable();
        if (report.Charging is { } charging)
            entries = entries.Append(charging);
        foreach (var item in entries)
        {
            var scenario = item.Basis == ForecastBasis.Scenario && report.ScenarioCategory is { } category
                ? " · " + (Enum.TryParse<ApplicationCategory>(category, out var known) ? ViewModel.EnumText(known) : category) : "";
            forecast.Children.Add(Panel(Section(ViewModel.EnumText(item.Basis) + scenario,
                Text(ViewModel.Format("ForecastBand", Duration(item.TypicalSeconds), Duration(item.MinimumSeconds),
                    Duration(item.MaximumSeconds))),
                Text(ViewModel.Format("ForecastQuality", ViewModel.EnumText(item.Confidence), N(item.PowerW, "W"),
                    N(item.CoveragePercent, "%"), item.Observations), secondary: true))));
        }
        if (forecast.Children.Count == 2)
            forecast.Children.Add(Text(T("NoForecast")));
        return forecast;
    }

    private string InsightText(EnergyInsight finding) => finding.Kind switch
    {
        InsightKind.BrightnessAssociation or InsightKind.RefreshAssociation or InsightKind.ProfileAssociation =>
            ViewModel.Format("Association", ViewModel.EnumText(finding.Kind), finding.Label, N(finding.First, "W"),
                finding.Comparison, N(finding.Second, "W"), finding.Observations),
        InsightKind.BusyApplications or InsightKind.BackgroundActivity =>
            ViewModel.Format("AppInsight", ViewModel.EnumText(finding.Kind), finding.Label, N(finding.First, "%"), N(finding.Second, "%")),
        InsightKind.StandbyDrain => ViewModel.Format("StandbyInsight", N(finding.First, "Wh/h")),
        InsightKind.CapacityChange => ViewModel.Format("CapacityInsight", N(finding.First, T("PercentageUnit")), N(finding.Second, "%")),
        _ => ViewModel.Format("NumericInsight", ViewModel.EnumText(finding.Kind), N(finding.First, "W"),
            N(finding.Second, "W"), finding.Observations)
    };

    private bool ReadCalendarWindow(ComboBox period, TextBox start, TextBox end, out HistoryWindow range)
    {
        var now = DateTimeOffset.Now;
        if (period.SelectedIndex == CalendarPresets.Length - 1)
            return ParseLocalWindow(start, end, now, out range);
        var today = now.Date;
        var week = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
        var month = new DateTime(today.Year, today.Month, 1);
        var first = period.SelectedIndex switch
        {
            1 => today.AddDays(-1), 2 => week, 3 => week.AddDays(-7), 4 => month,
            5 => month.AddMonths(-1), 6 => new DateTime(today.Year, 1, 1), _ => today
        };
        var last = period.SelectedIndex switch
        {
            1 => new DateTimeOffset(today), 3 => new DateTimeOffset(week), 5 => new DateTimeOffset(month), _ => now.AddSeconds(1)
        };
        range = new(new DateTimeOffset(first), last);
        return true;
    }

    private bool ParseLocalWindow(TextBox start, TextBox end, DateTimeOffset now, out HistoryWindow range)
    {
        range = default;
        var culture = ViewModel.Preferences.Language.Length == 0 ? CultureInfo.CurrentCulture
            : CultureInfo.GetCultureInfo(ViewModel.Preferences.Language);
        if (!DateTimeOffset.TryParse(start.Text, culture, DateTimeStyles.AssumeLocal, out var from)
            || !DateTimeOffset.TryParse(end.Text, culture, DateTimeStyles.AssumeLocal, out var until)
            || from >= until || from < DateTimeOffset.UnixEpoch || until > now.AddDays(1))
        {
            Notice(InfoBarSeverity.Warning, T("InvalidDates"));
            return false;
        }
        range = new(from, until);
        return true;
    }

    private void BuildSessionComparisons()
    {
        var period = PeriodPicker(10);
        var (custom, from, until) = CustomDates();
        var source = new ListView { SelectionMode = ListViewSelectionMode.Multiple, MaxHeight = 340 };
        var summary = new StackPanel { Spacing = 14 };
        var work = _pageWork!.Token;
        async Task Load(CancellationToken token)
        {
            if (!ReadWindow(period, from, until, out var range))
                return;
            var sessions = await ViewModel.RequestAsync<BatteryHistory.Application.SessionPage>(new(CollectorProtocol.Version,
                CollectorOperation.SessionPage, range.Start, range.End, 24), token);
            token.ThrowIfCancellationRequested();
            source.ItemsSource = sessions.Items.Select(item => new SessionChoice(item.Session.Id, SessionRow(item))).ToArray();
            summary.Children.Clear();
        }
        async Task CompareSessions(CancellationToken token)
        {
            var selected = source.SelectedItems.OfType<SessionChoice>().ToArray();
            if (selected.Length is < 2 or > 4)
            {
                Notice(InfoBarSeverity.Informational, T("ComparePick"));
                return;
            }
            var analyses = new List<SessionAnalysisData>();
            foreach (var item in selected)
                analyses.Add(await ReadSessionAnalysisAsync(item.Id, token));
            token.ThrowIfCancellationRequested();
            DrawComparison(summary, analyses);
        }
        period.SelectionChanged += (_, _) => custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
        PageContent.Children.Add(Text(T("ComparePick"), secondary: true));
        PageContent.Children.Add(Wrap(period, Button(T("Refresh"), async (_, _) => await QueryAsync(Load, work)),
            Button(T("CompareBatteries"), (_, _) => BuildPage("PackComparison"))));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(source);
        PageContent.Children.Add(Button(T("CompareSessions"), async (_, _) => await QueryAsync(CompareSessions, work)));
        PageContent.Children.Add(summary);
        if (!_smokeTest)
            _ = QueryAsync(Load, work);
    }

    private void DrawComparison(StackPanel summary, List<SessionAnalysisData> items)
    {
        summary.Children.Clear();
        var first = items[0];
        var same = first.DesignWh is > 0 && first.BatteryIds.Length > 0 && items.All(item =>
            item.BatteryIds.Order(StringComparer.Ordinal).SequenceEqual(first.BatteryIds.Order(StringComparer.Ordinal)) &&
            item.DesignWh.HasValue && Math.Abs(item.DesignWh.Value - first.DesignWh.Value) / first.DesignWh.Value <= .1 &&
            item.CoveragePercent >= 65 && item.AveragePowerW < 0 && Math.Abs((item.StartPercent ?? -100) - (first.StartPercent ?? 100)) <= 20);
        summary.Children.Add(Text(T(same ? "ComparableConditions" : "DifferentConditions"), secondary: true));
        var peak = Math.Max(1, items.Max(item => Math.Abs(item.AveragePowerW ?? 0)));
        summary.Children.Add(Wrap(items.Select(item =>
        {
            var power = new ProgressBar { Maximum = peak, Value = Math.Abs(item.AveragePowerW ?? 0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(power, T("Average"));
            return (FrameworkElement)Panel(Section(Date(item.Started), Text(ComparisonText(item)), power));
        }).ToArray()));
    }

    private string ComparisonText(SessionAnalysisData item) => string.Join(Environment.NewLine, new[]
    {
        Row(T("Duration"), Duration(item.DurationSeconds)), Row(T("StartPercent"), N(item.StartPercent, "%")),
        Row(T("HistoryMetricRemainingWh"), N(item.StartingCapacityWh, "Wh")), Row(T("DesignWh"), N(item.DesignWh, "Wh")),
        Row(T("HistoryMetricDischargedWh"), N(item.DischargedWh, "Wh")), Row(T("Average"), N(item.AveragePowerW, "W")),
        Row(T("PeakDischarge"), N(item.PeakPowerW, "W")), Row(T("Coverage"), N(item.CoveragePercent, "%")),
        Row(ViewModel.EnumText(HardwareMetric.CpuUsage), N(item.Cpu?.Mean, "%")),
        Row(ViewModel.EnumText(HardwareMetric.GpuUsage), N(item.Gpu?.Mean, "%")),
        Row(ViewModel.EnumText(HardwareMetric.DisplayBrightness), N(item.Brightness?.Mean, "%")),
        Row(ViewModel.EnumText(HardwareMetric.DisplayRefresh), N(item.Refresh?.Mean, "Hz")),
        Row(ViewModel.EnumText(HardwareMetric.PowerScheme), item.PowerProfile ?? T("Unknown")),
        Row(ViewModel.EnumText(HardwareProvider.Wifi), OffOrOn(item.Wifi)),
        Row(ViewModel.EnumText(HardwareProvider.Bluetooth), OffOrOn(item.Bluetooth)), Row(T("Health"), N(item.Health, "%")),
        Row(T("Tags"), string.IsNullOrEmpty(item.Tags) ? T("Unknown") : item.Tags),
        string.Join(", ", item.Applications.Take(6).Select(app => app.Executable + " · " + (app.CustomCategory ?? ViewModel.EnumText(app.Category))))
    });

    private string Row(string label, string value) => ViewModel.Format("TooltipRow", label, value);
    private string OffOrOn(bool? value) => T(value is null ? "Unknown" : value.Value ? "ValueOn" : "ValueOff");

    private Task<SessionAnalysisData> ReadSessionAnalysisAsync(Guid id, CancellationToken token) =>
        ViewModel.RequestAsync<SessionAnalysisData>(new(CollectorProtocol.Version, CollectorOperation.SessionAnalysis, SessionId: id), token);

    private sealed record SessionChoice(Guid Id, string Caption)
    {
        public override string ToString() => Caption;
    }
}
