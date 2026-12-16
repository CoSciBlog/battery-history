using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private Action<string>? _selectBattery;

    private void BuildHistoryPage(HistoryMetric initialMetric, bool compare = false, bool statistics = false)
    {
        var isHistory = _page == "History";
        var metric = Picker(T("Metric"), Enum.GetValues<HistoryMetric>().Select(value => ViewModel.EnumText(value)), (int)initialMetric);
        var period = PeriodPicker(initialMetric == HistoryMetric.Health ? 14 : 7);
        var batteries = Picker(T("Battery"), [T("Aggregate")]);
        var comparison = Picker(T("CompareWith"), [T("None")]);
        var display = Picker(T("ChartType"), Enum.GetValues<ChartDisplay>().Select(value => ViewModel.EnumText(value)),
            (int)ViewModel.Preferences.ChartDisplay);
        var minimum = new CheckBox { Content = T("Minimum"), IsChecked = statistics };
        var maximum = new CheckBox { Content = T("Maximum"), IsChecked = statistics };
        var mean = new CheckBox { Content = T("Average"), IsChecked = true };
        var markers = new CheckBox { Content = T("Markers"), IsChecked = true };
        var chart = new HistoryChart { Height = 315 };
        var details = Text("", secondary: true);
        var (custom, fromText, toText) = CustomDates();
        var pageToken = _pageWork!.Token;
        var scope = HistoryWindow.Resolve(7, DateTimeOffset.UtcNow, ViewModel.Catalog);
        HistorySeries? series = null;
        HistorySeries? other = null;
        HistorySeries? runtime = null;
        HistorySeries? chargingTime = null;
        HistoryRuntimeForecast? forecast = null;
        var shownMetric = initialMetric;
        string? shownBattery = null;
        var includesPresent = false;
        var refreshedAt = DateTimeOffset.MinValue;
        var syncing = false;
        string? pendingBattery = null;

        bool IsLivePeriod() => period.SelectedIndex is >= 0 and not (9 or 15);

        HistoryRuntimeForecast? ReadForecast(DateTimeOffset now) =>
            isHistory && includesPresent && IsLivePeriod() && ViewModel.ConnectionError is null &&
            shownMetric is HistoryMetric.Percent or HistoryMetric.EstimatedRuntimeHours
                ? HistoryRuntimeForecast.FromOverview(ViewModel.Overview, shownBattery, now, scope.Start)
                : null;

        void Draw(bool preserveZoom = false)
        {
            forecast = ReadForecast(DateTimeOffset.UtcNow);
            chart.Update(ViewModel, shownMetric, scope, series, (ChartDisplay)Math.Max(0, display.SelectedIndex),
                minimum.IsChecked == true, maximum.IsChecked == true, markers.IsChecked == true, comparison: other,
                comparisonName: comparison.SelectedItem as string, includeMean: mean.IsChecked == true,
                runtime: runtime, chargingTime: chargingTime, forecast: forecast, preserveZoom: preserveZoom);
            var events = series?.Markers ?? [];
            details.Text = events.Length == 0 ? "" : ViewModel.Format("ChartMarkers",
                events.Count(item => item.Kind == "Gap"), events.Count(item => item.Kind == "Session"));
        }

        void SyncCatalog()
        {
            if (ViewModel.Catalog?.Batteries is not { } known)
                return;
            syncing = true;
            var selected = batteries.SelectedIndex;
            var selection = comparison.SelectedIndex;
            batteries.ItemsSource = new[] { T("Aggregate") }.Concat(known.Select(ViewModel.BatteryName)).ToArray();
            comparison.ItemsSource = new[] { T("None") }.Concat(known.Select(ViewModel.BatteryName)).ToArray();
            batteries.SelectedIndex = Math.Clamp(selected, 0, known.Length);
            comparison.SelectedIndex = Math.Clamp(selection, 0, known.Length);
            if (pendingBattery is not null)
            {
                var index = Array.FindIndex(known, value => value.Id == pendingBattery);
                if (index >= 0)
                    batteries.SelectedIndex = index + 1;
                pendingBattery = null;
            }
            syncing = false;
        }

        async Task LoadHistory(CancellationToken token, bool automatic)
        {
            if (ViewModel.Catalog is null || !automatic && period.SelectedIndex == 14)
            {
                await ViewModel.RefreshCatalogAsync(token);
                token.ThrowIfCancellationRequested();
                SyncCatalog();
            }
            if (!ReadWindow(period, fromText, toText, out var range))
                return;
            var livePeriod = IsLivePeriod();
            var selectedMetric = (HistoryMetric)Math.Max(metric.SelectedIndex, 0);
            var battery = BatterySelection(batteries);
            var secondBattery = compare ? BatterySelection(comparison) : null;
            if (battery is null && selectedMetric is HistoryMetric.VoltageV or HistoryMetric.CurrentA or HistoryMetric.TemperatureC)
            {
                series = null;
                other = null;
                runtime = null;
                chargingTime = null;
                includesPresent = false;
                shownMetric = selectedMetric;
                Draw();
                Notice(InfoBarSeverity.Informational, T("SelectBattery"));
                return;
            }
            var result = await ViewModel.SeriesAsync(range, selectedMetric, battery, token);
            var compared = secondBattery is null || secondBattery == battery ? null
                : await ViewModel.SeriesAsync(range, selectedMetric, secondBattery, token);
            var showTimeEstimates = isHistory && selectedMetric == HistoryMetric.Percent;
            var estimated = showTimeEstimates
                ? await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedRuntimeHours, battery, token) : null;
            var estimatedCharging = showTimeEstimates
                ? await ViewModel.ReadOptionalSeriesAsync(range, HistoryMetric.EstimatedChargingHours, battery, token) : null;
            token.ThrowIfCancellationRequested();
            scope = range;
            series = result;
            other = compared;
            runtime = estimated;
            chargingTime = estimatedCharging;
            shownMetric = selectedMetric;
            shownBattery = battery;
            includesPresent = livePeriod;
            refreshedAt = DateTimeOffset.UtcNow;
            Draw(preserveZoom: automatic);
        }

        Task Load(CancellationToken token) => LoadHistory(token, automatic: false);

        async void Selection(object sender, SelectionChangedEventArgs args)
        {
            custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
            if (syncing)
                return;
            if (forecast is not null && !IsLivePeriod())
                Draw();
            if (period.SelectedIndex != 15)
                await QueryAsync(Load, pageToken);
        }

        foreach (var picker in new[] { metric, period, batteries, comparison })
            picker.SelectionChanged += Selection;
        display.SelectionChanged += (_, _) => Draw();
        foreach (var check in new[] { minimum, maximum, markers, mean })
            check.Click += (_, _) => Draw();
        _selectBattery = id =>
        {
            pendingBattery = id;
            SyncCatalog();
            _ = QueryAsync(Load, pageToken);
        };
        PageContent.Children.Add(Wrap(compare ? [metric, period, batteries, comparison] : [metric, period, batteries]));
        PageContent.Children.Add(custom);
        if (isHistory)
            PageContent.Children.Add(HistoryExportMenu(period, fromText, toText, pageToken));
        PageContent.Children.Add(Panel(chart));
        PageContent.Children.Add(details);
        var tools = new StackPanel { Spacing = 8 };
        tools.Children.Add(Wrap(display, mean, minimum, maximum, markers,
            Button(T("Refresh"), async (_, _) =>
            {
                if (ViewModel.Catalog is not null)
                {
                    await QueryAsync(async token =>
                    {
                        await ViewModel.RefreshCatalogAsync(token);
                        token.ThrowIfCancellationRequested();
                        SyncCatalog();
                        await Load(token);
                    }, pageToken);
                }
                else
                    await QueryAsync(Load, pageToken);
            }),
            Button(T("ResetZoom"), (_, _) => chart.ResetZoom())));
        tools.Children.Add(Wrap(Button(T("ZoomIn"), (_, _) => chart.AdjustWindow(.5, 0)),
            Button(T("ZoomOut"), (_, _) => chart.AdjustWindow(2, 0)),
            Button(T("PanEarlier"), (_, _) => chart.AdjustWindow(1, -.4)),
            Button(T("PanLater"), (_, _) => chart.AdjustWindow(1, .4))));
        tools.Children.Add(Text(T("HistoryHelp"), secondary: true));
        PageContent.Children.Add(new Expander { Header = T("ChartOptions"), Content = tools, HorizontalAlignment = HorizontalAlignment.Stretch });
        SyncCatalog();
        Draw();
        if (isHistory)
            _renderLive = () =>
            {
                if ((ReadForecast(DateTimeOffset.UtcNow) is null) != (forecast is null))
                    Draw(preserveZoom: true);
            };
        var initiallyConnected = ViewModel.Overview is not null && ViewModel.ConnectionError is null;
        _refreshVisible = async token =>
        {
            if (!initiallyConnected || series is null)
            {
                await Load(token);
                initiallyConnected = series is not null;
            }
            else if (forecast is not null && DateTimeOffset.UtcNow - refreshedAt >= TimeSpan.FromMinutes(1))
            {
                if (ViewModel.Overview?.Recording.Paused == true)
                {
                    refreshedAt = DateTimeOffset.UtcNow;
                    Draw(preserveZoom: true);
                }
                else
                    await LoadHistory(token, automatic: true);
            }
        };
        _ = QueryAsync(Load, pageToken);
    }

    private void BuildEvents()
    {
        var period = PeriodPicker(7);
        var (custom, start, end) = CustomDates();
        var list = new ListView { MaxHeight = 550, SelectionMode = ListViewSelectionMode.None };
        var hint = Text("", secondary: true);
        var work = _pageWork!.Token;
        async Task Read(CancellationToken token)
        {
            if (period.SelectedIndex == 14)
                await ViewModel.RefreshCatalogAsync(token);
            token.ThrowIfCancellationRequested();
            if (!ReadWindow(period, start, end, out var range))
                return;
            var series = await ViewModel.SeriesAsync(range, HistoryMetric.Percent, null, token);
            var hardware = await ViewModel.RequestAsync<HardwareEvent[]>(new(CollectorProtocol.Version,
                CollectorOperation.HardwareEvents, range.Start, range.End, 96), token);
            token.ThrowIfCancellationRequested();
            var rows = series.Markers.Select(marker => (marker.At, Text: MarkerLine(marker)))
                .Concat(hardware.Select(item => (item.At, Text: HardwareEventLine(item))))
                .OrderByDescending(item => item.At).Take(128).Select(item => item.Text).ToArray();
            list.ItemsSource = rows;
            hint.Text = rows.Length == 0 ? T("NoEvents") : ViewModel.Format("EventCount", rows.Length);
        }
        period.SelectionChanged += async (_, _) =>
        {
            custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
            if (period.SelectedIndex != 15)
                await QueryAsync(Read, work);
        };
        PageContent.Children.Add(period);
        PageContent.Children.Add(custom);
        PageContent.Children.Add(Button(T("Refresh"), async (_, _) => await QueryAsync(Read, work)));
        PageContent.Children.Add(hint);
        PageContent.Children.Add(list);
        _ = QueryAsync(Read, work);
    }

    private string MarkerLine(HistoryMarker item)
    {
        var label = item.Kind switch
        {
            "Session" => T("SessionBoundary"), "Gap" => T("MeasurementGap"), "ClockChanged" => T("ClockChanged"),
            "ChargingPhase" => T("ChargeStateCharging"), "DischargingPhase" => T("ChargeStateDischarging"),
            "MainsPhase" => T("PowerSourceExternal"),
            _ => Enum.TryParse<BatteryHistory.Domain.PowerEvent>(item.Kind, out var signal)
                ? ViewModel.EnumText(signal) : item.Kind
        };
        return item.End is null ? ViewModel.Format("EventLine", Date(item.At), label)
            : ViewModel.Format("GapLine", Date(item.At), Date(item.End), label);
    }

    private ComboBox PeriodPicker(int index) => Picker(T("Period"), HistoryWindow.Presets.Select(T), index);

    private (FrameworkElement Panel, TextBox Start, TextBox End) CustomDates()
    {
        var now = DateTimeOffset.Now;
        var start = new TextBox { Header = T("From"), Text = Date(now.AddDays(-1)), MaxLength = 70 };
        var end = new TextBox { Header = T("To"), Text = Date(now), MaxLength = 70 };
        var panel = Wrap(start, end);
        panel.Visibility = Visibility.Collapsed;
        return (panel, start, end);
    }

    private bool ReadWindow(ComboBox period, TextBox start, TextBox end, out HistoryWindow range)
    {
        range = default;
        var now = DateTimeOffset.UtcNow;
        if (period.SelectedIndex != 15)
        {
            range = HistoryWindow.Resolve(period.SelectedIndex, now, ViewModel.Catalog);
            return true;
        }

        return ParseLocalWindow(start, end, now, out range);
    }

    private string? BatterySelection(ComboBox picker) =>
        picker.SelectedIndex > 0 && ViewModel.Catalog?.Batteries is { } known && picker.SelectedIndex <= known.Length
            ? known[picker.SelectedIndex - 1].Id : null;
}
