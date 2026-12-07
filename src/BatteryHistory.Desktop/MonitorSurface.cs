using System.Globalization;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BatteryHistory.Desktop;

internal sealed class MonitorSurface : Window
{
    private readonly StackPanel ThemePanel = new() { Padding = new(14), Spacing = 8 };
    private readonly StackPanel ChargeRow = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
    private readonly FontIcon BatteryIcon = new() { FontSize = 26 };
    private readonly TextBlock ChargeText = new() { FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock StateText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly StackPanel Readings = new() { Spacing = 5 };
    private readonly StackPanel Plots = new() { Spacing = 7 };
    private readonly ShellViewModel _model;
    private readonly bool _overlay;
    private readonly nint _handle;
    private readonly Action<SurfacePreferences> _saved;
    private readonly Action _closed;
    private readonly Dictionary<SurfaceField, TextBlock> _values = [];
    private readonly Dictionary<HistoryMetric, HistoryChart> _charts = [];
    private SurfacePreferences _settings;
    private bool _placing;
    private bool _closing;
    private bool _visible;
    private DateTimeOffset _lastChart;
    private DateTimeOffset _lastTopologyCheck;
    private WindowDisplay? _placedOn;
    private ScreenRectangle _programBounds;
    private CancellationTokenSource? _work;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _persist;

    internal MonitorSurface(ShellViewModel model, bool overlay, SurfacePreferences settings,
        Action<SurfacePreferences> saved, Action closed)
    {
        _model = model;
        _overlay = overlay;
        _settings = settings;
        _saved = saved;
        _closed = closed;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        AppWindow.IsShownInSwitchers = false;
        Title = model.Text(overlay ? "GamingOverlay" : "DesktopWidget");
        ChargeRow.Children.Add(BatteryIcon);
        ChargeRow.Children.Add(ChargeText);
        ThemePanel.Children.Add(ChargeRow);
        ThemePanel.Children.Add(StateText);
        ThemePanel.Children.Add(Readings);
        ThemePanel.Children.Add(Plots);
        var scroll = new ScrollViewer
        {
            Content = ThemePanel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        scroll.ActualThemeChanged += (_, _) =>
        {
            if (!_closing)
                SetBackground(scroll);
        };
        SetBackground(scroll);
        Content = scroll;
        _persist = DispatcherQueue.CreateTimer();
        _persist.IsRepeating = false;
        _persist.Interval = TimeSpan.FromMilliseconds(450);
        _persist.Tick += (_, _) => SavePlacement();
        AppWindow.Changed += (_, args) =>
        {
            if (_visible && !_placing && !_closing && !_settings.ClickThrough && (args.DidPositionChange || args.DidSizeChange))
            {
                _persist.Stop();
                _persist.Start();
            }
        };
        Closed += (_, _) =>
        {
            _closing = true;
            _visible = false;
            _persist.Stop();
            _work?.Cancel();
            _closed();
        };
        Configure(settings);
    }

    internal bool IsShowing => _visible;
    internal bool VerifyNativeWindow() => _visible && AppWindow.IsVisible && WindowDisplays.FromWindow(_handle) is { } area &&
        NotificationArea.WindowBounds(_handle) is var bounds && bounds.Left >= area.Work.Left && bounds.Top >= area.Work.Top &&
        bounds.Right <= area.Work.Right && bounds.Bottom <= area.Work.Bottom &&
        NotificationArea.IsClickThrough(_handle) == _settings.ClickThrough;

    internal void CloseSurface()
    {
        _closing = true;
        Close();
    }

    internal void Configure(SurfacePreferences settings)
    {
        _settings = settings;
        _lastChart = default;
        _work?.Cancel();
        var theme = settings.Theme;
        ((FrameworkElement)Content).RequestedTheme = theme == AppTheme.Light ? ElementTheme.Light : theme == AppTheme.Dark
            ? ElementTheme.Dark : ElementTheme.Default;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = settings.AlwaysOnTop;
            presenter.IsResizable = !settings.ClickThrough;
            presenter.IsMinimizable = !settings.ClickThrough;
            presenter.IsMaximizable = false;
            presenter.SetBorderAndTitleBar(!settings.ClickThrough, !settings.ClickThrough);
        }
        NotificationArea.SetPopupStyle(_handle, settings.ClickThrough, settings.Opacity, settings.ClickThrough);
        var accent = uint.Parse(settings.Accent.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var brush = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, (byte)(accent >> 16), (byte)(accent >> 8), (byte)accent));
        BatteryIcon.Foreground = brush;
        ChargeText.Foreground = brush;
        StateText.Foreground = brush;
        ChargeText.FontSize = Math.Clamp(settings.FontSize * 2, 20, 54);
        var fields = settings.Fields(_overlay);
        BatteryIcon.Visibility = fields.Contains(SurfaceField.Icon) ? Visibility.Visible : Visibility.Collapsed;
        ChargeText.Visibility = fields.Contains(SurfaceField.Percent) ? Visibility.Visible : Visibility.Collapsed;
        ChargeRow.Visibility = fields.Any(field => field is SurfaceField.Icon or SurfaceField.Percent)
            ? Visibility.Visible : Visibility.Collapsed;
        _values.Clear();
        _charts.Clear();
        Readings.Children.Clear();
        Plots.Children.Clear();
        foreach (var field in fields)
        {
            if (field is SurfaceField.Icon or SurfaceField.Percent)
                continue;
            if (field is SurfaceField.LevelChart or SurfaceField.PowerChart)
            {
                var history = new HistoryChart { Height = 125 };
                var metric = field == SurfaceField.LevelChart ? HistoryMetric.Percent : HistoryMetric.PowerW;
                _charts.Add(metric, history);
                Plots.Children.Add(history);
            }
            else
            {
                var text = new TextBlock { FontSize = settings.FontSize, TextWrapping = TextWrapping.Wrap };
                _values.Add(field, text);
                Readings.Children.Add(text);
            }
        }
        if (_visible)
            Place();
    }

    internal void SetVisibility(bool show)
    {
        if (_closing || show == _visible)
            return;
        _visible = show;
        if (show)
        {
            Place();
            AppWindow.Show(activateWindow: false);
        }
        else
        {
            _work?.Cancel();
            AppWindow.Hide();
        }
    }

    internal async Task RenderAsync(CancellationToken token)
    {
        if (!_visible || _closing)
            return;
        var now = DateTimeOffset.UtcNow;
        if (now - _lastTopologyCheck >= TimeSpan.FromSeconds(10))
        {
            _lastTopologyCheck = now;
            var display = ChooseDisplay();
            if (display != _placedOn)
                Place(display);
        }
        var overview = _model.Overview;
        var frame = overview?.Live?.Snapshot;
        var percent = frame?.Total.Percent;
        ChargeText.Text = _model.Number(percent, "%");
        BatteryIcon.Glyph = char.ConvertFromUtf32(0xe850 + (percent is double p ? Math.Clamp((int)(p / 10), 0, 10) : 0));
        AutomationProperties.SetName(BatteryIcon, ChargeText.Text);
        StateText.Text = frame is null || _model.ConnectionError is not null ? _model.StatusText
            : _model.EnumText(frame.Power);
        foreach (var (field, value) in _values)
            value.Text = _model.Format("TooltipRow", _model.EnumText(field), Field(field, frame, overview?.Session));
        if (_charts.Count == 0 || _work is not null || DateTimeOffset.UtcNow - _lastChart < TimeSpan.FromSeconds(Math.Max(10, _settings.Seconds)))
            return;

        _lastChart = DateTimeOffset.UtcNow;
        using var visibility = CancellationTokenSource.CreateLinkedTokenSource(token);
        _work = visibility;
        try
        {
            var end = DateTimeOffset.UtcNow.AddSeconds(1);
            var range = new HistoryWindow(end.AddMinutes(-15), end);
            foreach (var (metric, chart) in _charts.ToArray())
            {
                var points = await _model.SeriesAsync(range, metric, null, visibility.Token);
                visibility.Token.ThrowIfCancellationRequested();
                chart.Update(_model, metric, range, points, ChartDisplay.Line, false, false, false, compact: true);
            }
        }
        catch (OperationCanceledException) when (visibility.IsCancellationRequested) { }
        catch (CollectorUnavailableException) { }
        finally { _work = null; }
    }

    private string Field(SurfaceField field, BatterySnapshot? frame, EnergySession? session)
    {
        var total = frame?.Total;
        return field switch
        {
            SurfaceField.Capacity => _model.Number(total?.RemainingWh, "Wh"),
            SurfaceField.Power => _model.Number(total?.PowerW, "W"),
            SurfaceField.AveragePower => _model.Number(session?.AverageW, "W"),
            SurfaceField.RunTime => _model.Duration(total?.RemainingSeconds ?? frame?.SystemRemainingSeconds),
            SurfaceField.ChargeTime => _model.Duration(total?.ChargingSeconds),
            SurfaceField.Health => _model.Number(BatteryMath.Health(total?.FullWh, total?.DesignWh), "%"),
            SurfaceField.SessionDuration => _model.Duration(session?.ElapsedSeconds),
            SurfaceField.DischargedEnergy => _model.Number(session is { CoveredSeconds: > 0 } ? session.DischargedWh : null, "Wh"),
            SurfaceField.Cpu => _model.Number(Hardware(HardwareProvider.Cpu, HardwareMetric.CpuUsage), "%"),
            SurfaceField.Gpu => _model.Number(Hardware(HardwareProvider.Gpu, HardwareMetric.GpuUsage), "%"),
            SurfaceField.CpuTemperature => _model.Number(Hardware(HardwareProvider.Cpu, HardwareMetric.CpuTemperature), "°C"),
            SurfaceField.GpuTemperature => _model.Number(Hardware(HardwareProvider.Gpu, HardwareMetric.GpuTemperature), "°C"),
            SurfaceField.Ram => _model.Number(Hardware(HardwareProvider.Ram, HardwareMetric.RamUsage), "%"),
            SurfaceField.Vram => _model.Number(Hardware(HardwareProvider.Vram, HardwareMetric.VramUsed), "MiB"),
            SurfaceField.Fps => _model.Number(_model.CurrentFps, "FPS"),
            SurfaceField.FrameTime => _model.Number(_model.CurrentFrameTime, "ms"),
            SurfaceField.FpsPerWatt => _model.Number(_model.LiveFrames?.BatteryFpsPerWatt, "FPS/W"),
            _ => _model.Text("Unknown")
        };
    }

    private double? Hardware(HardwareProvider provider, HardwareMetric metric) =>
        _model.Hardware?.Frames.FirstOrDefault(frame => frame.Provider == provider && frame.Status == ProviderAvailability.Available)
            ?.Values.FirstOrDefault(value => value.Metric == metric && value.Device.Length == 0)?.Number;

    private static void SetBackground(ScrollViewer scroll)
    {
        var level = scroll.ActualTheme == ElementTheme.Dark ? (byte)31 : (byte)250;
        scroll.Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, level, level, level));
    }

    private WindowDisplay? ChooseDisplay()
    {
        var displays = WindowDisplays.All();
        return displays.FirstOrDefault(display => display.Id == _settings.Monitor) ?? displays.FirstOrDefault();
    }

    private void Place(WindowDisplay? display = null)
    {
        var area = display ?? ChooseDisplay();
        if (area is null)
            return;
        var work = new WindowBounds(area.Work.Left, area.Work.Top, area.Work.Right - area.Work.Left, area.Work.Bottom - area.Work.Top);
        var selected = area.Id == _settings.Monitor;
        _placing = true;
        try
        {
            NotificationArea.PlacePopup(_handle, work.X + work.Width / 2, work.Y + work.Height / 2, 20, 20, _settings.AlwaysOnTop);
            var scale = NotificationArea.Dpi(_handle) / 96d;
            var width = Math.Min(work.Width, (int)Math.Round(_settings.Width * scale));
            var height = Math.Min(work.Height, (int)Math.Round(_settings.Height * scale));
            var left = _settings.Anchor is SurfaceAnchor.TopLeft or SurfaceAnchor.BottomLeft;
            var top = _settings.Anchor is SurfaceAnchor.TopLeft or SurfaceAnchor.TopRight;
            var x = selected && _settings.X is int savedX ? savedX : left ? work.X + 12 : work.X + work.Width - width - 12;
            var y = selected && _settings.Y is int savedY ? savedY : top ? work.Y + 12 : work.Y + work.Height - height - 12;
            var bounds = new WindowBounds(x, y, width, height).Within(work);
            NotificationArea.PlacePopup(_handle, bounds.X, bounds.Y, bounds.Width, bounds.Height, _settings.AlwaysOnTop);
            _programBounds = NotificationArea.WindowBounds(_handle);
            _placedOn = area;
        }
        finally { _placing = false; }
    }

    private void SavePlacement()
    {
        if (_placing || !_visible || _closing || WindowDisplays.FromWindow(_handle) is not { } area ||
            NotificationArea.WindowBounds(_handle) == _programBounds)
            return;
        var size = AppWindow.Size;
        var position = AppWindow.Position;
        var scale = 96d / NotificationArea.Dpi(_handle);
        var placed = _settings with
        {
            X = position.X, Y = position.Y, Monitor = area.Id,
            Width = Math.Clamp((int)Math.Round(size.Width * scale), 180, 950),
            Height = Math.Clamp((int)Math.Round(size.Height * scale), 100, 950)
        };
        if (placed.IsValid() && placed != _settings)
        {
            _settings = placed;
            _placedOn = area;
            _saved(placed);
        }
    }
}
