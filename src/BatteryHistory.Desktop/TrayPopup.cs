using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Serilog;

namespace BatteryHistory.Desktop;

internal sealed class TrayPopup : Window
{
    private readonly ShellViewModel _model;
    private readonly NotificationArea _tray;
    private readonly MainWindow _main;
    private readonly nint _handle;
    private readonly DispatcherQueueTimer _timer;
    private readonly StackPanel _content = new() { Spacing = 6, Padding = new(15) };
    private CancellationTokenSource? _refresh;
    private ScreenRectangle _icon;
    private bool _passive;
    private bool _updating;
    private DateTimeOffset _lastUpdate;
    private DateTimeOffset _left;
    private DateTimeOffset _opened;
    private ApplicationSummary[] _appActivity = [];

    internal TrayPopup(ShellViewModel model, NotificationArea tray, MainWindow main)
    {
        _model = model;
        _tray = tray;
        _main = main;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Title = model.Text("AppTitle");
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        AppWindow.IsShownInSwitchers = false;
        Content = new ScrollViewer
        {
            Content = _content,
            Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["ApplicationPageBackgroundThemeBrush"],
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(220);
        _timer.Tick += (_, _) => CheckPointer();
        Closed += (_, _) =>
        {
            _timer.Stop();
            _refresh?.Cancel();
        };
        Activated += (_, args) =>
        {
            if (IsOpen && !_passive && args.WindowActivationState == WindowActivationState.Deactivated)
                Hide();
        };
        ((UIElement)Content).KeyDown += (_, args) =>
        {
            if (args.Key == global::Windows.System.VirtualKey.Escape)
            {
                args.Handled = true;
                Hide();
            }
        };
    }

    internal bool IsOpen { get; private set; }

    internal void Show(bool passive)
    {
        if (IsOpen && !_passive && passive || !_tray.TryGetPlacement(out _icon, out var work))
            return;
        _passive = passive;
        _opened = DateTimeOffset.UtcNow;
        _left = default;
        var preferences = _model.Preferences;
        _content.RequestedTheme = preferences.Theme switch
        {
            AppTheme.Dark => ElementTheme.Dark, AppTheme.Light => ElementTheme.Light, _ => ElementTheme.Default
        };
        NotificationArea.SetPopupStyle(_handle, passive, passive ? preferences.TooltipOpacity : 100);
        NotificationArea.PlacePopup(_handle, _icon.CenterX, _icon.CenterY, 20, 20);
        var dpi = NotificationArea.Dpi(_handle) / 96d;
        var fields = SelectedFields();
        var rows = fields.Count(field => field is not (TooltipField.PercentChart or TooltipField.PowerChart));
        var charts = fields.Length - rows;
        var estimatedHeight = 75 + rows * (preferences.TooltipFont + 10) + charts * 115;
        var width = Math.Max(1, Math.Min((int)(preferences.TooltipWidth * dpi), work.Width - 12));
        var height = Math.Max(1, Math.Min((int)(Math.Min(estimatedHeight, preferences.TooltipHeight) * dpi), work.Height - 12));
        var above = _icon.Top - work.Top;
        var below = work.Bottom - _icon.Bottom;
        var toLeft = _icon.Left - work.Left;
        var toRight = work.Right - _icon.Right;
        var x = _icon.CenterX - width / 2;
        var y = above >= below ? _icon.Top - height - 4 : _icon.Bottom + 4;
        if (above < height && below < height)
        {
            x = toLeft >= toRight ? _icon.Left - width - 4 : _icon.Right + 4;
            y = _icon.CenterY - height / 2;
        }
        x = Math.Clamp(x, work.Left + 4, Math.Max(work.Left + 4, work.Right - width - 4));
        y = Math.Clamp(y, work.Top + 4, Math.Max(work.Top + 4, work.Bottom - height - 4));
        NotificationArea.PlacePopup(_handle, x, y, width, height);
        IsOpen = true;
        Render(fields);
        AppWindow.Show(activateWindow: !passive);
        if (!passive)
            Activate();
        _lastUpdate = default;
        _timer.Start();
        RequestUpdate();
    }

    internal void Hide()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        _timer.Stop();
        _refresh?.Cancel();
        AppWindow.Hide();
        _content.Children.Clear();
    }

    internal async void RequestUpdate()
    {
        if (!IsOpen || _updating || DateTimeOffset.UtcNow - _lastUpdate < TimeSpan.FromSeconds(_model.Preferences.TooltipRefresh))
            return;
        _updating = true;
        _lastUpdate = DateTimeOffset.UtcNow;
        using var refresh = new CancellationTokenSource();
        _refresh = refresh;
        try
        {
            var fields = SelectedFields();
            if (fields.Any(field => field >= TooltipField.Brightness))
            {
                await _model.ReadHardwareAsync(refresh.Token);
                refresh.Token.ThrowIfCancellationRequested();
                if (fields.Contains(TooltipField.ActiveApplications) && _model.Hardware?.Preferences.TrackApplications == true)
                {
                    var now = DateTimeOffset.UtcNow;
                    _appActivity = (await _model.RequestAsync<ApplicationPage>(new(CollectorProtocol.Version,
                        CollectorOperation.Applications, now.AddMinutes(-5), now.AddSeconds(1), 3,
                        Applications: new(Sort: ApplicationSort.Cpu)), refresh.Token)).Items;
                }
                else
                    _appActivity = [];
            }
            var charts = Render(fields);
            if (charts.Count == 0)
                return;
            var end = DateTimeOffset.UtcNow.AddSeconds(1);
            var range = new HistoryWindow(end.AddMinutes(-_model.Preferences.TooltipMinutes), end);
            foreach (var (metric, chart) in charts)
            {
                var history = await _model.SeriesAsync(range, metric, null, refresh.Token);
                refresh.Token.ThrowIfCancellationRequested();
                chart.Update(_model, metric, range, history, ChartDisplay.Line, false, false, false, compact: true);
            }
        }
        catch (OperationCanceledException) when (refresh.IsCancellationRequested) { }
        catch (CollectorUnavailableException exception)
        {
            Log.Debug("Tray chart data unavailable ({Code})", exception.Code);
        }
        finally
        {
            _refresh = null;
            _updating = false;
        }
    }

    private void CheckPointer()
    {
        if (!IsOpen)
            return;
        if (_passive)
        {
            var cursor = NotificationArea.Cursor();
            var inside = _icon.Contains(cursor.X, cursor.Y) || NotificationArea.WindowBounds(_handle).Contains(cursor.X, cursor.Y);
            if (inside)
                _left = default;
            else if (_left == default)
                _left = DateTimeOffset.UtcNow;
            else if (DateTimeOffset.UtcNow - _left > TimeSpan.FromMilliseconds(460) &&
                DateTimeOffset.UtcNow - _opened > TimeSpan.FromMilliseconds(550))
            {
                Hide();
                return;
            }
        }
        RequestUpdate();
    }

    private TooltipField[] SelectedFields() => !_passive ? DesktopPreferences.Fields(TooltipProfile.Compact)
        : _model.Preferences.Profile == TooltipProfile.Custom ? _model.Preferences.CustomFields
        : DesktopPreferences.Fields(_model.Preferences.Profile);

    private List<(HistoryMetric Metric, HistoryChart Chart)> Render(TooltipField[] fields)
    {
        var charts = new List<(HistoryMetric, HistoryChart)>();
        _content.Children.Clear();
        _content.Children.Add(new TextBlock
        {
            Text = _model.StatusText, TextWrapping = TextWrapping.Wrap, FontSize = _model.Preferences.TooltipFont
        });
        string? group = null;
        foreach (var field in fields)
        {
            var section = field switch
            {
                TooltipField.Boot or TooltipField.Uptime => "System",
                TooltipField.Started or TooltipField.Duration or TooltipField.StartPercent or TooltipField.Average
                    or TooltipField.Peak or TooltipField.DischargedWh or TooltipField.ChargedWh => "CurrentSession",
                TooltipField.PercentChart or TooltipField.PowerChart => "History",
                >= TooltipField.Brightness => "Hardware",
                _ => "Energy"
            };
            if (_model.Preferences.GroupTooltip && section != group)
            {
                var heading = new TextBlock { Text = _model.Text(section), Margin = new(0, 5, 0, 0) };
                heading.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
                _content.Children.Add(heading);
                group = section;
            }
            if (field is TooltipField.PercentChart or TooltipField.PowerChart)
            {
                var chart = new HistoryChart { Height = 122 };
                var metric = field == TooltipField.PercentChart ? HistoryMetric.Percent : HistoryMetric.PowerW;
                var end = DateTimeOffset.UtcNow;
                chart.Update(_model, metric, new(end.AddMinutes(-5), end), null, ChartDisplay.Line, false, false, false, compact: true);
                charts.Add((metric, chart));
                _content.Children.Add(chart);
            }
            else
                _content.Children.Add(new TextBlock
                {
                    Text = _model.Format("TooltipRow", _model.EnumText(field), FieldValue(field)),
                    FontSize = _model.Preferences.TooltipFont, TextWrapping = TextWrapping.Wrap
                });
        }

        if (!_passive)
        {
            var open = new Button { Content = _model.Text("Dashboard") };
            open.Click += (_, _) => { Hide(); _main.ShowPage("Dashboard"); };
            _content.Children.Add(open);
        }
        return charts;
    }

    private string FieldValue(TooltipField field)
    {
        var overview = _model.Overview;
        var frame = overview?.Live?.Snapshot;
        var total = frame?.Total;
        var battery = frame?.Batteries.Length == 1 ? frame.Batteries[0] : null;
        var session = overview?.Session;
        var measured = session is not null && (session.CoveredSeconds > 0 || session.Quality.HasFlag(DataQuality.Reconstructed));

        return field switch
        {
            TooltipField.Percent => _model.Number(total?.Percent, "%"),
            TooltipField.RemainingWh => _model.Number(total?.RemainingWh, "Wh"),
            TooltipField.FullWh => _model.Number(total?.FullWh, "Wh"),
            TooltipField.DesignWh => _model.Number(total?.DesignWh, "Wh"),
            TooltipField.PowerW => _model.Number(total?.PowerW, "W"),
            TooltipField.Average => _model.Number(session?.AverageW, "W"),
            TooltipField.Peak => _model.Number(session?.PeakChargeW is null && session?.PeakDischargeW is null
                ? null : Math.Max(session?.PeakChargeW ?? 0, session?.PeakDischargeW ?? 0), "W"),
            TooltipField.RemainingTime => _model.Duration(total?.RemainingSeconds ?? frame?.SystemRemainingSeconds),
            TooltipField.ChargingTime => _model.Duration(total?.ChargingSeconds),
            TooltipField.Boot => _model.Date(overview?.Live?.Machine.BootAt),
            TooltipField.Uptime => _model.Duration(overview?.Live?.Machine.UptimeMilliseconds / 1000d),
            TooltipField.Started => _model.Date(session?.StartedAt),
            TooltipField.Duration => _model.Duration(session?.ElapsedSeconds),
            TooltipField.StartPercent => _model.Number(session?.StartPercent, "%"),
            TooltipField.DischargedWh => _model.Number(measured ? session?.DischargedWh : null, "Wh"),
            TooltipField.ChargedWh => _model.Number(measured ? session?.ChargedWh : null, "Wh"),
            TooltipField.Health => _model.Number(BatteryMath.Health(total?.FullWh, total?.DesignWh), "%"),
            TooltipField.VoltageV => _model.Number(battery?.VoltageV, "V"),
            TooltipField.CurrentA => _model.Number(battery?.CurrentA, "A"),
            TooltipField.TemperatureC => _model.Number(battery?.TemperatureC, "°C"),
            TooltipField.Cycles => _model.Number(battery?.CycleCount),
            TooltipField.Brightness => HardwareValueText(HardwareProvider.Display, HardwareMetric.DisplayBrightness),
            TooltipField.RefreshRate => HardwareValueText(HardwareProvider.Display, HardwareMetric.DisplayRefresh),
            TooltipField.Wifi => HardwareValueText(HardwareProvider.Wifi, HardwareMetric.Connected),
            TooltipField.Bluetooth => HardwareValueText(HardwareProvider.Bluetooth, HardwareMetric.Enabled),
            TooltipField.Wwan => HardwareValueText(HardwareProvider.Wwan, HardwareMetric.Connected),
            TooltipField.PowerProfile => HardwareValueText(HardwareProvider.Power, HardwareMetric.PowerScheme),
            TooltipField.Cpu => HardwareValueText(HardwareProvider.Cpu, HardwareMetric.CpuUsage),
            TooltipField.Gpu => HardwareValueText(HardwareProvider.Gpu, HardwareMetric.GpuUsage),
            TooltipField.ActiveApplications => _appActivity.Length == 0 ? _model.Text("Unknown")
                : string.Join(", ", _appActivity.Select(item => item.Executable)),
            _ => _model.Text("Unknown")
        };
    }

    private string HardwareValueText(HardwareProvider provider, HardwareMetric metric)
    {
        var value = _model.Hardware?.Frames.FirstOrDefault(frame => frame.Provider == provider &&
            frame.Status == ProviderAvailability.Available)?.Values.FirstOrDefault(item => item.Metric == metric && item.Device.Length == 0);
        if (value is null)
            return _model.Text("Unknown");
        return value.Text ?? (metric is HardwareMetric.Connected or HardwareMetric.Enabled
            ? _model.Text(value.Number > 0 ? "ValueOn" : "ValueOff") : _model.Number(value.Number, HardwareMetrics.Unit(metric)));
    }
}
