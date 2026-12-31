using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildSessions()
    {
        const int pageSize = 24;
        var kinds = new[]
        {
            (SessionKind.All, "SessionKindAll"), (SessionKind.OnBattery, "PowerSourceBattery"),
            (SessionKind.ActiveCharging, "SessionKindCharging"), (SessionKind.OnMains, "PowerSourceExternal"),
            (SessionKind.Sleep, "MachinePowerStateSleeping"), (SessionKind.Hibernate, "MachinePowerStateHibernate"),
            (SessionKind.Off, "MachinePowerStateOff"), (SessionKind.Awake, "MachinePowerStateAwake")
        };
        var period = PeriodPicker(14);
        var kind = Picker(T("SessionType"), kinds.Select(item => T(item.Item2)));
        var (customDates, from, until) = CustomDates();
        var timeline = new SessionTimeline(ViewModel, SessionType, OpenSession);
        var list = new ListView { MaxHeight = 510, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is StackPanel { Tag: Guid id })
                OpenSession(id);
        };
        var label = Text("");
        var work = _pageWork!.Token;
        var page = 0;
        var loaded = false;
        var timelineLoaded = false;
        Guid? lastSession = null;
        Guid? lastTimelineSession = null;

        var previous = new Button { Content = T("Previous"), IsEnabled = false };
        var next = new Button { Content = T("Next"), IsEnabled = false };

        async Task LoadList(CancellationToken token)
        {
            if (!ReadWindow(period, from, until, out var dates))
                return;
            var liveSession = ViewModel.Overview?.Session?.Id;
            var selection = kinds[Math.Max(0, kind.SelectedIndex)].Item1;
            var response = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage,
                dates.Start, dates.End, pageSize, Filter: new(selection, Page: page)), token);
            token.ThrowIfCancellationRequested();
            list.ItemsSource = response.Items.Select(item => SessionListItem(item.Session)).ToArray();
            label.Text = response.Items.Length == 0 ? T("NoSessions") : ViewModel.Format("Page", page + 1);
            previous.IsEnabled = page > 0;
            next.IsEnabled = response.HasNext;
            lastSession = liveSession;
            loaded = true;
        }

        async Task LoadTimeline(CancellationToken token)
        {
            var now = DateTimeOffset.UtcNow;
            var liveSession = ViewModel.Overview?.Session?.Id;
            var recent = new Dictionary<Guid, EnergySession>();
            for (var index = 0; ; index++)
            {
                var response = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage,
                    now - SessionTimeline.Lookback, now.AddMilliseconds(1), pageSize, Filter: new(Page: index)), token);
                token.ThrowIfCancellationRequested();
                foreach (var item in response.Items)
                    recent.TryAdd(item.Session.Id, item.Session);
                if (!response.HasNext)
                    break;
            }
            timeline.Update(recent.Values, now);
            lastTimelineSession = liveSession;
            timelineLoaded = true;
        }

        async Task Load(CancellationToken token)
        {
            await LoadList(token);
            if (!timelineLoaded)
                await LoadTimeline(token);
        }

        Task ReloadFirstPage()
        {
            page = 0;
            return QueryAsync(Load, work);
        }

        customDates.Visibility = Visibility.Visible;
        var custom = new StackPanel { Spacing = 8, Visibility = Visibility.Collapsed };
        custom.Children.Add(customDates);
        custom.Children.Add(Button(T("ApplyFilters"), async (_, _) => await ReloadFirstPage()));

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
        period.SelectionChanged += async (_, _) =>
        {
            custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
            if (period.SelectedIndex != 15)
                await ReloadFirstPage();
        };
        kind.SelectionChanged += async (_, _) => await ReloadFirstPage();

        PageContent.Children.Add(Panel(Section(T("SessionTimeline"), timeline)));
        PageContent.Children.Add(Wrap(period, kind));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(list);
        PageContent.Children.Add(Wrap(previous, label, next));

        _renderLive = () =>
        {
            var active = ViewModel.Overview?.Session;
            if (timelineLoaded)
                timeline.Advance(DateTimeOffset.UtcNow, active);
            if (active is not null && list.Items.OfType<StackPanel>().FirstOrDefault(item => Equals(item.Tag, active.Id)) is { } row)
                UpdateSessionListItem(row, active);
        };
        _refreshVisible = async token =>
        {
            var active = ViewModel.Overview?.Session?.Id;
            if (!timelineLoaded || lastTimelineSession != active)
                await LoadTimeline(token);
            if (period.SelectedIndex != 15 && (!loaded || page == 0 && lastSession != active))
                await LoadList(token);
        };
        _ = QueryAsync(Load, work);
    }

    private StackPanel SessionListItem(EnergySession session)
    {
        var row = new StackPanel
        {
            Tag = session.Id, Margin = new(0, 7, 0, 7), Spacing = 2,
            Children = { Text("", "BodyStrongTextBlockStyle"), Text(""), Text("", "CaptionTextBlockStyle") }
        };
        UpdateSessionListItem(row, session);
        return row;
    }

    private void UpdateSessionListItem(StackPanel row, EnergySession session)
    {
        ((TextBlock)row.Children[0]).Text = $"{SessionType(session)} · {Duration(session.ElapsedSeconds)}";
        ((TextBlock)row.Children[1]).Text = ViewModel.SessionTimes(session);
        var battery = (TextBlock)row.Children[2];
        battery.Text = ViewModel.SessionBatteryRow(session);
        battery.Visibility = battery.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string SessionRow(SessionDetails detail)
    {
        var item = detail.Session;
        var summary = ViewModel.Format("SessionRow", Date(item.StartedAt), SessionType(item),
            item.EndedAt is null ? T("Ongoing") : Duration(item.ElapsedSeconds));
        var battery = ViewModel.SessionBatteryRow(item);
        return battery.Length > 0 ? summary + Environment.NewLine + battery : summary;
    }

    private void BuildCurrentSession()
    {
        var work = _pageWork!.Token;
        var empty = Text("");
        PageContent.Children.Add(empty);
        Guid? shownId = null;
        HistoryChart? chart = null;
        var lastHistory = DateTimeOffset.MinValue;

        void ClearSession()
        {
            if (chart is not null)
            {
                PageContent.Children.Clear();
                PageContent.Children.Add(empty);
                chart = null;
                shownId = null;
            }
            empty.Text = T(ViewModel.Overview is null || ViewModel.ConnectionError is not null
                ? "WaitingForCollector" : "NoCurrentSession");
        }

        async Task Refresh(CancellationToken token)
        {
            if (ViewModel.ConnectionError is not null || ViewModel.Overview?.Session is not { } item)
            {
                ClearSession();
                return;
            }
            if (shownId != item.Id || chart is null)
            {
                PageContent.Children.Clear();
                chart = AddSessionDetails(item, work);
                shownId = item.Id;
                lastHistory = DateTimeOffset.MinValue;
            }
            else
                PageContent.Children[1] = SessionSummary(item);

            var now = DateTimeOffset.UtcNow;
            if (chart is null || now >= lastHistory && now - lastHistory < TimeSpan.FromMinutes(1))
                return;
            await RefreshSessionHistoryAsync(chart, item, token);
            lastHistory = now;
        }

        _renderLive = () =>
        {
            if (ViewModel.ConnectionError is not null)
                ClearSession();
        };
        _refreshVisible = Refresh;
        _ = QueryAsync(Refresh, work, showProgress: false);
    }

    private void OpenSession(Guid id)
    {
        SetBackPage(_page);
        _page = "SessionDetails";
        _pageWork?.Cancel();
        _pageWork?.Dispose();
        _pageWork = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var work = _pageWork.Token;
        _renderLive = null;
        _refreshVisible = null;
        ViewModel.PageTitle = T("SessionDetails");
        PageContent.Children.Clear();
        PageScroll.ChangeView(null, 0, null, disableAnimation: true);

        _ = QueryAsync(async token =>
        {
            var detail = await ViewModel.RequestAsync<SessionDetails>(new(CollectorProtocol.Version,
                CollectorOperation.SessionDetails, SessionId: id), token);
            token.ThrowIfCancellationRequested();
            var chart = AddSessionDetails(detail.Session, work);
            if (chart is not null)
                await RefreshSessionHistoryAsync(chart, detail.Session, token);
        }, work);
    }

    private HistoryChart? AddSessionDetails(EnergySession item, CancellationToken work)
    {
        PageContent.Children.Add(Button(T("ExportSession"), async (_, _) =>
            await SaveHistoryExportAsync(new(CollectorProtocol.Version, SessionId: item.Id), work)));
        PageContent.Children.Add(SessionSummary(item));
        if (item.Machine == MachinePowerState.Off)
        {
            PageContent.Children.Add(Panel(Section(ViewModel.ShutdownChange(item),
                Text(T(item.HasEnergy() || item.PercentChange.HasValue ? "ShutdownChangeHint" : "ShutdownMissingHint"),
                    secondary: true))));
            return null;
        }
        var chart = new HistoryChart { Height = 255 };
        PageContent.Children.Add(Panel(chart));
        return chart;
    }

    private Grid SessionSummary(EnergySession item) => Cards((T("SessionType"), SessionType(item)),
        (T("Started"), Date(item.StartedAt)), (T("Ended"), item.EndedAt is null ? T("Ongoing") : Date(item.EndedAt)),
        (T("Duration"), Duration(item.ElapsedSeconds)),
        (T(item.Machine == MachinePowerState.Off ? "BeforeShutdown" : "StartPercent"), N(item.StartPercent, "%")),
        (T(item.Machine == MachinePowerState.Off ? "AfterStartup" : "EndPercent"), N(item.EndPercent, "%")),
        (T("HistoryMetricDischargedWh"), N(SessionEnergy(item, charging: false), "Wh")),
        (T("HistoryMetricChargedWh"), N(SessionEnergy(item, charging: true), "Wh")));

    private async Task RefreshSessionHistoryAsync(HistoryChart chart, EnergySession item, CancellationToken token)
    {
        var start = item.StartedAt;
        var end = item.EndedAt ?? DateTimeOffset.UtcNow;
        if (start > end)
            (start, end) = (end, start);
        var range = new HistoryWindow(start, end.AddMilliseconds(1));
        var percent = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
        token.ThrowIfCancellationRequested();
        chart.Update(ViewModel, HistoryMetric.Percent, range, percent, ViewModel.Preferences.ChartDisplay, false, false, true);
    }

    private NumberBox Numeric(string key, double value, double minimum, double maximum) => new()
    {
        Header = T(key), Value = value, Minimum = minimum, Maximum = maximum,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten
    };
}
