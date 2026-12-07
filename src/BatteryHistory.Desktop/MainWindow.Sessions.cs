using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildSessions(SessionKind initialKind)
    {
        const int pageSize = 24;
        var kind = Picker(T("SessionType"), Enum.GetValues<SessionKind>().Select(value => ViewModel.EnumText(value)), (int)initialKind);
        var order = Picker(T("Sort"), Enum.GetValues<SessionOrder>().Select(value => ViewModel.EnumText(value)));
        var battery = Picker(T("Battery"), [T("Aggregate")]);
        var search = new TextBox { Header = T("Search"), PlaceholderText = T("SearchHint"), MaxLength = 150 };
        var period = PeriodPicker(14);
        var minDuration = Numeric("MinimumDuration", double.NaN, 0, 1000000);
        var minEnergy = Numeric("MinimumEnergy", double.NaN, 0, 1000000);
        var minPower = Numeric("MinimumPower", double.NaN, 0, 1000000);
        var minCharge = Numeric("MinimumChargePower", double.NaN, 0, 1000000);
        var minDischarge = Numeric("MinimumDischargePower", double.NaN, 0, 1000000);
        var (custom, fromText, toText) = CustomDates();
        var list = new ListView { MaxHeight = 510, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        var rows = Array.Empty<SessionDetails>();
        var label = Text("");
        var page = 0;
        var work = _pageWork!.Token;
        var previous = new Button { Content = T("Previous"), IsEnabled = false };
        var next = new Button { Content = T("Next"), IsEnabled = false };
        previous.Click += async (_, _) =>
        {
            page = Math.Max(0, page - 1);
            await QueryAsync(Load, work);
        };
        next.Click += async (_, _) =>
        {
            page++;
            await QueryAsync(Load, work);
        };
        period.SelectionChanged += (_, _) => custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;

        async Task Load(CancellationToken token)
        {
            if (ViewModel.Catalog is null)
                await ViewModel.RefreshCatalogAsync(token);
            token.ThrowIfCancellationRequested();
            if (ViewModel.Catalog?.Batteries is { } known && battery.Items.Count != known.Length + 1)
            {
                battery.ItemsSource = new[] { T("Aggregate") }.Concat(known.Select(ViewModel.BatteryName)).ToArray();
                battery.SelectedIndex = 0;
            }
            if (!ReadWindow(period, fromText, toText, out var dates))
                return;
            var filter = new SessionFilter((SessionKind)kind.SelectedIndex, (SessionOrder)order.SelectedIndex, page,
                string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim(), Optional(minDuration), Optional(minEnergy),
                Optional(minPower), BatterySelection(battery), Optional(minCharge), Optional(minDischarge));
            var response = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage,
                dates.Start, dates.End, pageSize, Filter: filter), token);
            token.ThrowIfCancellationRequested();
            rows = response.Items;
            list.ItemsSource = rows.Select((item, index) => new SessionListRow(index, SessionRow(item))).ToArray();
            label.Text = rows.Length == 0 ? T("NoSessions") : ViewModel.Format("Page", page + 1);
            previous.IsEnabled = page > 0;
            next.IsEnabled = response.HasNext;
        }

        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is SessionListRow item && item.Index < rows.Length)
                OpenSession(rows[item.Index].Session.Id);
        };
        PageContent.Children.Add(Wrap(period, kind, order, battery, search, minDuration, minEnergy, minPower, minCharge, minDischarge));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(Button(T("ApplyFilters"), async (_, _) =>
        {
            page = 0;
            await QueryAsync(Load, work);
        }));
        PageContent.Children.Add(list);
        PageContent.Children.Add(Wrap(previous, label, next));
        _ = QueryAsync(Load, work);
    }

    private sealed record SessionListRow(int Index, string Label)
    {
        public override string ToString() => Label;
    }

    private string SessionRow(SessionDetails detail)
    {
        var item = detail.Session;
        var summary = ViewModel.Format("SessionRow", Date(item.StartedAt), SessionType(item), Duration(item.ElapsedSeconds),
            N(item.StartPercent, "%"), N(item.EndPercent, "%"),
            N(SessionEnergy(item, charging: false), "Wh"), N(SessionEnergy(item, charging: true), "Wh"));
        return detail.Annotation is { Tags.Length: > 0 } annotation ? summary + Environment.NewLine + annotation.Tags : summary;
    }

    internal void OpenCurrentSession()
    {
        ShowPage("Sessions");
        if (ViewModel.Overview?.Session is { } session)
            OpenSession(session.Id);
    }

    private void OpenSession(Guid id)
    {
        var back = _page == "Dashboard" || _page == "Live" ? _page : _page == "ChargingHistory" ? "ChargingHistory" : "Sessions";
        _pageWork?.Cancel();
        _pageWork?.Dispose();
        _pageWork = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var work = _pageWork.Token;
        _renderLive = null;
        _refreshVisible = null;
        ViewModel.PageTitle = T("SessionDetails");
        PageContent.Children.Clear();
        PageScroll.ChangeView(null, 0, null, disableAnimation: true);
        PageContent.Children.Add(Button(T("Back"), (_, _) => GoTo(back, force: true)));

        _ = QueryAsync(async token =>
        {
            var detail = await ViewModel.RequestAsync<SessionDetails>(new(CollectorProtocol.Version,
                CollectorOperation.SessionDetails, SessionId: id), token);
            if (ViewModel.Catalog is null)
                await ViewModel.RefreshCatalogAsync(token);
            token.ThrowIfCancellationRequested();
            var item = detail.Session;
            PageContent.Children.Add(Cards((T("SessionType"), SessionType(item)),
                (T("Started"), Date(item.StartedAt)), (T("Ended"), Date(item.EndedAt)), (T("Duration"), Duration(item.ElapsedSeconds)),
                (T("StartPercent"), N(item.StartPercent, "%")), (T("EndPercent"), N(item.EndPercent, "%")),
                (T("PercentChange"), N(item.PercentChange, T("PercentageUnit"))),
                (T("HistoryMetricDischargedWh"), N(SessionEnergy(item, charging: false), "Wh")),
                (T("HistoryMetricChargedWh"), N(SessionEnergy(item, charging: true), "Wh")), (T("Average"), N(item.AverageW, "W")),
                (T("PeakCharge"), N(item.PeakChargeW, "W")), (T("PeakDischarge"), N(item.PeakDischargeW, "W")),
                (T("BeginReason"), ViewModel.EnumText(item.BeginReason)), (T("EndReason"), item.EndReason.HasValue
                    ? ViewModel.EnumText(item.EndReason.Value) : T("Ongoing")), (T("Quality"), ViewModel.Quality(item.Quality)),
                (T("MeasurementGap"), N(item.Gaps)), (T("Coverage"), N(item.CoveragePercent, "%")),
                (T("ActiveTime"), Duration(item.ActiveSeconds)), (T("StandbyTime"), Duration(item.StandbySeconds)),
                (T("EquivalentCycles"), N(item.EquivalentCycles))));
            var names = item.BatteryIds.Select(battery => ViewModel.Catalog?.Batteries.FirstOrDefault(entry => entry.Id == battery) is { } entry
                ? ViewModel.BatteryName(entry) : battery).ToArray();
            PageContent.Children.Add(Section(T("Batteries"), Text(names.Length > 0 ? string.Join(Environment.NewLine, names) : T("Unknown"))));
            var note = new TextBox
            {
                Header = T("Note"), Text = detail.Annotation?.Note ?? "", AcceptsReturn = true, MinHeight = 75,
                TextWrapping = TextWrapping.Wrap, MaxLength = 4000
            };
            var tags = new TextBox { Header = T("Tags"), Text = detail.Annotation?.Tags ?? "", MaxLength = 250 };
            var save = Button(T("Save"), async (_, _) =>
            {
                if (await SaveAnnotationAsync(id, note.Text, tags.Text, work))
                    Notice(InfoBarSeverity.Success, T("Saved"));
            });
            PageContent.Children.Add(Section(T("Annotation"), tags, note, save));
            var rangeStart = item.StartedAt;
            var rangeEnd = item.EndedAt ?? DateTimeOffset.UtcNow;
            if (rangeStart > rangeEnd)
                (rangeStart, rangeEnd) = (rangeEnd, rangeStart);
            var range = new HistoryWindow(rangeStart, rangeEnd.AddMilliseconds(1));
            var percent = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
            var power = await ViewModel.SeriesAsync(range, HistoryMetric.PowerW, null, token);
            token.ThrowIfCancellationRequested();
            var levelChart = new HistoryChart { Height = 255 };
            var powerChart = new HistoryChart { Height = 255 };
            PageContent.Children.Add(Panel(levelChart));
            PageContent.Children.Add(Panel(powerChart));
            levelChart.Update(ViewModel, HistoryMetric.Percent, range, percent, ViewModel.Preferences.ChartDisplay, false, false, true);
            powerChart.Update(ViewModel, HistoryMetric.PowerW, range, power, ViewModel.Preferences.ChartDisplay, false, false, true);
            var events = percent.Markers.Select(marker => Text(MarkerLine(marker))).ToArray();
            PageContent.Children.Add(Section(T("Events"), events.Length > 0 ? events : [Text(T("NoEvents"))]));
            await AddSessionAnalysisAsync(id, range, token);
        }, work);
    }

    private async Task AddSessionAnalysisAsync(Guid id, HistoryWindow range, CancellationToken token)
    {
        var data = await ReadSessionAnalysisAsync(id, token);
        token.ThrowIfCancellationRequested();
        PageContent.Children.Add(Section(T("SessionResources"), Cards(
            (ViewModel.EnumText(HardwareMetric.CpuUsage), N(data.Cpu?.Mean, "%")),
            (T("PeakCpu"), N(data.Cpu?.Peak, "%")), (ViewModel.EnumText(HardwareMetric.GpuUsage), N(data.Gpu?.Mean, "%")),
            (T("PeakGpu"), N(data.Gpu?.Peak, "%")), (ViewModel.EnumText(HardwareMetric.RamUsed), N(data.Ram?.Mean, "MiB")),
            (T("PeakVram"), N(data.Vram?.Peak, "MiB")),
            (ViewModel.EnumText(HardwareMetric.DisplayBrightness), N(data.Brightness?.Mean, "%")),
            (ViewModel.EnumText(HardwareMetric.DisplayRefresh), N(data.Refresh?.Mean, "Hz")),
            (ViewModel.EnumText(HardwareMetric.PowerScheme), data.PowerProfile ?? T("Unknown")),
            (ViewModel.EnumText(HardwareProvider.Wifi), OffOrOn(data.Wifi)),
            (ViewModel.EnumText(HardwareProvider.Bluetooth), OffOrOn(data.Bluetooth)),
            (ViewModel.EnumText(HardwareProvider.Wwan), OffOrOn(data.Wwan)))));
        var apps = Section(T("Applications"), Text(T("AppEnergyUnavailable"), secondary: true));
        foreach (var app in data.Applications)
            apps.Children.Add(Text(ApplicationLine(app)));
        if (data.Applications.Length == 0)
            apps.Children.Add(Text(T("NoAppData")));
        PageContent.Children.Add(apps);
        var timeline = Section(T("SharedTimeline"));
        foreach (var (provider, metric) in new[] { (HardwareProvider.Cpu, HardwareMetric.CpuUsage), (HardwareProvider.Gpu, HardwareMetric.GpuUsage) })
        {
            var history = await ViewModel.HardwareSeriesAsync(range, new(provider, metric, ""), token);
            token.ThrowIfCancellationRequested();
            var chart = new HistoryChart { Height = 250 };
            timeline.Children.Add(Panel(chart));
            chart.UpdateHardware(ViewModel, metric, range, history);
        }
        if (data.Applications.FirstOrDefault(app => app.ForegroundSeconds > 0) is { } top)
        {
            var activity = await ViewModel.RequestAsync<ApplicationDetails>(new(CollectorProtocol.Version,
                CollectorOperation.ApplicationDetails, range.Start, range.End, ApplicationId: top.Id), token);
            token.ThrowIfCancellationRequested();
            var chart = new HistoryChart { Height = 220 };
            var points = activity.Activity.Select(item => new HistoryPoint(item.At, item.At, item.ForegroundSeconds,
                item.ForegroundSeconds, item.ForegroundSeconds, 1, false)).ToArray();
            timeline.Children.Add(Panel(chart));
            chart.UpdateActivity(ViewModel, ViewModel.Format("ForegroundTimeline", top.Executable), range, new(points, []));
        }
        var changes = data.Events.Select(item => (item.At, Text: HardwareEventLine(item)))
            .Concat((data.ApplicationEvents ?? []).Select(item => (item.At, Text: ApplicationEventLine(item))))
            .OrderBy(item => item.At);
        foreach (var item in changes)
            timeline.Children.Add(Text(item.Text));
        PageContent.Children.Add(timeline);
    }

    private string ApplicationEventLine(ApplicationEvent item) =>
        ViewModel.Format(item.IsStart ? "AppStarted" : "AppEnded", Date(item.At), item.Executable);

    private async Task<bool> SaveAnnotationAsync(Guid id, string note, string tags, CancellationToken pageToken)
    {
        var saved = false;
        await QueryAsync(async token =>
        {
            saved = await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.SaveAnnotation,
                SessionId: id, Annotation: new(note, tags)), token);
            token.ThrowIfCancellationRequested();
            if (!saved)
                Notice(InfoBarSeverity.Warning, T("NoSessions"));
        }, pageToken);
        return saved && !pageToken.IsCancellationRequested;
    }

    private NumberBox Numeric(string key, double value, double minimum, double maximum) => new()
    {
        Header = T(key), Value = value, Minimum = minimum, Maximum = maximum,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten
    };

    private static double? Optional(NumberBox box) => double.IsFinite(box.Value) ? box.Value : null;
}
