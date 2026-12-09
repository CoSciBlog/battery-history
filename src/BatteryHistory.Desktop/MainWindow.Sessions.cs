using BatteryHistory.Application;
using BatteryHistory.Contracts;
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
        var list = new ListView { MaxHeight = 510, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        var label = Text("");
        var work = _pageWork!.Token;
        var page = 0;
        var loaded = false;
        Guid? lastSession = null;
        SessionDetails[] rows = [];

        var previous = new Button { Content = T("Previous"), IsEnabled = false };
        var next = new Button { Content = T("Next"), IsEnabled = false };

        async Task Load(CancellationToken token)
        {
            if (!ReadWindow(period, from, until, out var dates))
                return;
            var liveSession = ViewModel.Overview?.Session?.Id;
            var selection = kinds[Math.Max(0, kind.SelectedIndex)].Item1;
            var response = await ViewModel.RequestAsync<SessionPage>(new(CollectorProtocol.Version, CollectorOperation.SessionPage,
                dates.Start, dates.End, pageSize, Filter: new(selection, Page: page)), token);
            token.ThrowIfCancellationRequested();
            rows = response.Items;
            list.ItemsSource = rows.Select((item, index) => new SessionListRow(index, SessionRow(item))).ToArray();
            label.Text = rows.Length == 0 ? T("NoSessions") : ViewModel.Format("Page", page + 1);
            previous.IsEnabled = page > 0;
            next.IsEnabled = response.HasNext;
            lastSession = liveSession;
            loaded = true;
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

        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is SessionListRow item && item.Index < rows.Length)
                OpenSession(rows[item.Index].Session.Id);
        };
        PageContent.Children.Add(Wrap(period, kind));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(list);
        PageContent.Children.Add(Wrap(previous, label, next));

        _refreshVisible = token => period.SelectedIndex != 15 &&
            (!loaded || page == 0 && lastSession != ViewModel.Overview?.Session?.Id) ? Load(token) : Task.CompletedTask;
        _ = QueryAsync(Load, work);
    }

    private sealed record SessionListRow(int Index, string Label)
    {
        public override string ToString() => Label;
    }

    private string SessionRow(SessionDetails detail)
    {
        var item = detail.Session;
        var summary = ViewModel.Format("SessionRow", Date(item.StartedAt), SessionType(item),
            item.EndedAt is null ? T("Ongoing") : Duration(item.ElapsedSeconds));
        return item.StartPercent.HasValue || item.EndPercent.HasValue
            ? summary + Environment.NewLine + ViewModel.Format("SessionBatteryRow", N(item.StartPercent, "%"), N(item.EndPercent, "%"))
            : summary;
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
            var item = detail.Session;
            PageContent.Children.Add(Button(T("ExportSession"), async (_, _) =>
                await SaveHistoryExportAsync(new(CollectorProtocol.Version, SessionId: id), work)));
            PageContent.Children.Add(Cards((T("SessionType"), SessionType(item)),
                (T("Started"), Date(item.StartedAt)), (T("Ended"), item.EndedAt is null ? T("Ongoing") : Date(item.EndedAt)),
                (T("Duration"), Duration(item.ElapsedSeconds)), (T("StartPercent"), N(item.StartPercent, "%")),
                (T("EndPercent"), N(item.EndPercent, "%")),
                (T("HistoryMetricDischargedWh"), N(SessionEnergy(item, charging: false), "Wh")),
                (T("HistoryMetricChargedWh"), N(SessionEnergy(item, charging: true), "Wh"))));
            var rangeStart = item.StartedAt;
            var rangeEnd = item.EndedAt ?? DateTimeOffset.UtcNow;
            if (rangeStart > rangeEnd)
                (rangeStart, rangeEnd) = (rangeEnd, rangeStart);
            var range = new HistoryWindow(rangeStart, rangeEnd.AddMilliseconds(1));
            var percent = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
            token.ThrowIfCancellationRequested();
            var levelChart = new HistoryChart { Height = 255 };
            PageContent.Children.Add(Panel(levelChart));
            levelChart.Update(ViewModel, HistoryMetric.Percent, range, percent, ViewModel.Preferences.ChartDisplay, false, false, true);
        }, work);
    }

    private NumberBox Numeric(string key, double value, double minimum, double maximum) => new()
    {
        Header = T(key), Value = value, Minimum = minimum, Maximum = maximum,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten
    };
}
