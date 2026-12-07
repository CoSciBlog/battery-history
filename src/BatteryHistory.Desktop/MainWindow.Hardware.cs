using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private static readonly HardwareProvider[] DeviceProviders =
    [
        HardwareProvider.Display, HardwareProvider.Wifi, HardwareProvider.Bluetooth, HardwareProvider.Wwan,
        HardwareProvider.Ethernet, HardwareProvider.Power, HardwareProvider.Usb
    ];

    private void BuildHardware(bool settingsOnly)
    {
        var work = _pageWork!.Token;
        var list = new StackPanel { Spacing = 10 };
        var kinds = Enum.GetValues<HardwareProvider>().Where(provider => !settingsOnly || DeviceProviders.Contains(provider)).ToArray();
        var provider = Picker(T("MeasurementSource"), new[] { T("AllProviders") }.Concat(kinds.Select(value => ViewModel.EnumText(value))));
        var seriesChoices = new List<HardwareSeriesQuery>();
        var seriesPicker = Picker(T("Metric"), [T("None")]);
        var period = PeriodPicker(3);
        var (custom, fromText, toText) = CustomDates();
        var chart = new HistoryChart { Height = 290, Visibility = Visibility.Collapsed };
        var preferences = new StackPanel { Spacing = 12 };
        HardwareOverview? data = ViewModel.Hardware;
        var stamp = DateTimeOffset.MinValue;

        void Draw()
        {
            if (data is null)
                return;
            var filter = provider.SelectedIndex > 0 ? (HardwareProvider?)kinds[provider.SelectedIndex - 1] : null;
            var frames = data.Frames.Where(frame => kinds.Contains(frame.Provider) && (filter is null || frame.Provider == filter)).ToArray();
            list.Children.Clear();
            foreach (var frame in frames)
            {
                var valueLines = frame.Values.OrderBy(item => item.Device, StringComparer.CurrentCulture)
                    .ThenBy(item => item.Metric).Select(value => HardwareLine(value)).ToArray();
                var status = ViewModel.EnumText(frame.Status);
                var content = new List<UIElement>
                {
                    Text(frame.Source is null ? status : ViewModel.Format("SourceStatus", frame.Source, status, Date(frame.At)), secondary: true)
                };
                if (valueLines.Length > 0)
                    content.Add(new ListView { ItemsSource = valueLines, SelectionMode = ListViewSelectionMode.None, MaxHeight = 240 });
                list.Children.Add(Panel(Section(ViewModel.EnumText(frame.Provider), [.. content])));
            }
            var previouslySelected = seriesPicker.SelectedIndex > 0 && seriesPicker.SelectedIndex <= seriesChoices.Count
                ? seriesChoices[seriesPicker.SelectedIndex - 1] : null;
            seriesChoices.Clear();
            seriesChoices.AddRange(frames.SelectMany(frame => frame.Values.Where(value => HardwareMetrics.IsNumericSeries(value.Metric))
                .Select(value => new HardwareSeriesQuery(frame.Provider, value.Metric, value.Device))).Distinct()
                .OrderBy(item => item.Device.Length == 0 ? 0 : 1).ThenBy(item => item.Provider).ThenBy(item => item.Metric));
            seriesPicker.ItemsSource = new[] { T("None") }.Concat(seriesChoices.Select(item =>
                ViewModel.Format("HardwareSeriesName", ViewModel.EnumText(item.Provider), ViewModel.EnumText(item.Metric),
                    item.Device.Length == 0 ? "" : item.Device))).ToArray();
            seriesPicker.SelectedIndex = previouslySelected is null ? 0 : seriesChoices.IndexOf(previouslySelected) + 1;
        }

        async Task Load(CancellationToken token)
        {
            data = await ViewModel.ReadHardwareAsync(token);
            token.ThrowIfCancellationRequested();
            stamp = DateTimeOffset.UtcNow;
            Draw();
            if (settingsOnly && preferences.Children.Count == 0)
                preferences.Children.Add(BuildProviderPreferences(data.Preferences, work));
        }

        async Task Plot(CancellationToken token)
        {
            var index = seriesPicker.SelectedIndex - 1;
            if (index < 0 || index >= seriesChoices.Count)
            {
                chart.Visibility = Visibility.Collapsed;
                return;
            }
            if (!ReadWindow(period, fromText, toText, out var dates))
                return;
            var series = seriesChoices[index];
            var history = await ViewModel.HardwareSeriesAsync(dates, series, token);
            token.ThrowIfCancellationRequested();
            chart.Visibility = Visibility.Visible;
            chart.UpdateHardware(ViewModel, series.Metric, dates, history);
        }

        provider.SelectionChanged += (_, _) => Draw();
        period.SelectionChanged += (_, _) => custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;
        PageContent.Children.Add(Wrap(provider, Button(T("Refresh"), async (_, _) => await QueryAsync(Load, work))));
        PageContent.Children.Add(Wrap(seriesPicker, period, Button(T("LoadSeries"), async (_, _) => await QueryAsync(Plot, work))));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(chart);
        PageContent.Children.Add(list);
        PageContent.Children.Add(preferences);
        _refreshVisible = async token =>
        {
            if (DateTimeOffset.UtcNow - stamp >= TimeSpan.FromSeconds(15))
                await Load(token);
        };
        Draw();
        if (!_smokeTest)
            _ = QueryAsync(Load, work);
    }

    private Border BuildProviderPreferences(TelemetryPreferences settings, CancellationToken work)
    {
        var edits = settings.Providers.Select(item => (item.Provider,
            Enabled: new CheckBox { Content = ViewModel.EnumText(item.Provider), IsChecked = item.Enabled },
            Seconds: Numeric("SampleSeconds", item.Seconds, 5, 300))).ToArray();
        var tracking = new CheckBox { Content = T("TrackApps"), IsChecked = settings.TrackApplications };
        var sample = Numeric("ProcessSeconds", settings.ProcessSeconds, 10, 120);
        var reserve = Numeric("ForecastReserveSetting", settings.ReservePercent, 0, 40);
        var retention = settings.Retention ?? new();
        var raw = Numeric("RawDays", retention.RawDays, 1, 365);
        var minute = Numeric("MinuteDays", retention.MinuteDays, 2, 7300);
        var five = Numeric("FiveMinuteDays", retention.FiveMinuteDays, 3, 7300);
        var hourly = Numeric("HourDays", retention.HourDays, 4, 7300);
        var rows = new List<UIElement> { Text(T("TelemetrySettingsBody"), secondary: true) };
        rows.AddRange(edits.Select(edit => Wrap(edit.Enabled, edit.Seconds)));
        rows.Add(Section(T("AppPrivacy"), Text(T("AppPrivacyBody"), secondary: true), Wrap(tracking, sample),
            Button(T("DeleteAppHistory"), async (_, _) => await DeleteApplicationHistoryAsync(work))));
        rows.Add(Section(T("Retention"), Text(T("RetentionBody"), secondary: true), Wrap(raw, minute, five, hourly)));
        rows.Add(Section(T("Forecast"), reserve));
        rows.Add(Button(T("SaveTelemetry"), async (_, _) => await QueryAsync(async token =>
        {
            var next = settings with
            {
                Providers = edits.Select(edit => new ProviderPreference(edit.Provider, edit.Enabled.IsChecked == true,
                    Integer(edit.Seconds))).ToArray(),
                TrackApplications = tracking.IsChecked == true,
                ProcessSeconds = Integer(sample), ReservePercent = Integer(reserve),
                Retention = new(Integer(raw), Integer(minute), Integer(five), Integer(hourly))
            };
            if (!next.IsValid())
            {
                Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
                return;
            }

            await ViewModel.RequestAsync<TelemetryPreferences>(new(CollectorProtocol.Version,
                CollectorOperation.SaveTelemetryPreferences, Telemetry: next), token);
            Notice(InfoBarSeverity.Success, T("Saved"));
        }, work)));
        return Panel(Section(T("ManageTelemetry"), [.. rows]));
    }

    private string HardwareLine(HardwareValue item)
    {
        var label = ViewModel.EnumText(item.Metric);
        var unit = HardwareMetrics.Unit(item.Metric);
        var value = item.Text ?? (item.Number is double number &&
            item.Metric is HardwareMetric.DisplayInternal or HardwareMetric.DisplayHdr or HardwareMetric.DisplayOn
                or HardwareMetric.DisplayVariableRefresh or HardwareMetric.DisplayDynamicRefresh or HardwareMetric.Connected or HardwareMetric.Enabled or HardwareMetric.EnergySaver
                or HardwareMetric.GpuActive or HardwareMetric.FlightMode
            ? T(number == 0 ? "ValueOff" : "ValueOn") : N(item.Number, unit));
        if (item.Metric == HardwareMetric.PowerSource)
            value = item.Number is double power ? T(power == 0 ? "PowerSourceBattery" : "PowerSourceExternal") : T("Unknown");
        if (item.Metric == HardwareMetric.PerformanceMode && item.Number is >= 0 and <= 6 and double mode)
            value = T("PowerMode" + (int)mode);
        return ViewModel.Format("HardwareLine", label, value, ViewModel.EnumText(item.Confidence), item.Device);
    }

    private string HardwareEventLine(HardwareEvent item) => ViewModel.Format("HardwareEventLine", Date(item.At),
        ViewModel.EnumText(item.Provider), ViewModel.EnumText(item.Kind),
        item.Metric is HardwareMetric metric ? ViewModel.EnumText(metric) : "",
        item.Before ?? T("Unknown"), item.After ?? T("Unknown"));

    private string HardwareSummary(HardwareProvider provider, HardwareMetric metric)
    {
        var frame = ViewModel.Hardware?.Frames.FirstOrDefault(value => value.Provider == provider && value.Status == ProviderAvailability.Available);
        var reading = frame?.Values.FirstOrDefault(value => value.Metric == metric && value.Device.Length == 0)
            ?? frame?.Values.FirstOrDefault(value => value.Metric == metric);
        if (reading is null)
            return T("Unknown");
        return reading.Text ?? (metric is HardwareMetric.Connected or HardwareMetric.Enabled
            ? T(reading.Number > 0 ? "ValueOn" : "ValueOff") : N(reading.Number, HardwareMetrics.Unit(metric)));
    }
}
