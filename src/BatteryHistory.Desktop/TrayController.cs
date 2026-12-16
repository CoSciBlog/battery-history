using System.Diagnostics;
using System.Globalization;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using Serilog;
using SkiaSharp;

namespace BatteryHistory.Desktop;

internal sealed class TrayController : IDisposable
{
    private readonly MainWindow _window;
    private readonly ShellViewModel _model;
    private readonly NotificationArea? _tray;
    private readonly DispatcherQueueTimer _hover;
    private readonly DispatcherQueueTimer _click;
    private readonly DispatcherQueueTimer _batteryRefresh;
    private Func<int?> _readBatteryPercent = WindowsBatteryProvider.ReadSystemBatteryPercent;
    private int? _systemBatteryPercent;
    private TrayPopup? _popup;
    private IconState? _displayed;
    private bool _disposed;
    private bool _richUnavailable;

    internal TrayController(MainWindow window, ShellViewModel model, Action<bool>? endSession)
    {
        _window = window;
        _model = model;
        _hover = window.DispatcherQueue.CreateTimer();
        _hover.IsRepeating = false;
        _hover.Tick += (_, _) => ShowPopup(passive: true);
        _click = window.DispatcherQueue.CreateTimer();
        _click.IsRepeating = false;
        _click.Interval = TimeSpan.FromMilliseconds(NotificationArea.DoubleClickMilliseconds);
        _click.Tick += (_, _) => ShowPopup(passive: false);
        _batteryRefresh = window.DispatcherQueue.CreateTimer();
        _batteryRefresh.Interval = TimeSpan.FromSeconds(2);
        _batteryRefresh.Tick += (_, _) => RefreshBatteryPercent();
        try
        {
            _tray = new(WinRT.Interop.WindowNative.GetWindowHandle(window), action =>
                window.DispatcherQueue.TryEnqueue(() => Receive(action)), endSession);
            RefreshBatteryPercent();
            _batteryRefresh.Start();
        }
        catch (InvalidOperationException exception)
        {
            Log.Warning("Tray integration failed ({ErrorType})", exception.GetType().Name);
        }
    }

    internal bool IsRegistered => _tray?.IsRegistered == true;

    internal bool Notify(string title, string body, bool warning) => _tray?.Notify(title, body, warning) == true;

    internal bool VerifyPopup(bool passive)
    {
        ShowPopup(passive);
        var correct = _popup?.IsOpen == true && _popup.AppWindow.IsVisible &&
            _popup.Content is ScrollViewer { Content: StackPanel content } &&
            content.Children.OfType<TextBlock>().Take(4).Select(row => row.Text)
                .SequenceEqual(_model.TraySummaryRows(SystemPercent(_model.Overview?.Live?.Snapshot))) &&
            content.Children.Count == 6 && content.Children[4] is TextBlock cpu &&
            cpu.Text.StartsWith(_model.Text("TrayCpuTdp"), StringComparison.Ordinal) && content.Children[5] is Button button &&
            button.Visibility == (passive ? Visibility.Collapsed : Visibility.Visible);
        _popup?.Hide();
        return correct;
    }

    internal async Task<bool> VerifyBatteryRefreshWhileHiddenAsync(CancellationToken token)
    {
        var read = _readBatteryPercent;
        var expected = _displayed?.Percent == 73 ? 74 : 73;
        _readBatteryPercent = () => expected;
        try
        {
            var elapsed = Stopwatch.StartNew();
            while (_displayed?.Percent != expected && elapsed.Elapsed < TimeSpan.FromSeconds(5))
                await Task.Delay(50, token);
            return _displayed?.Percent == expected && IsRegistered && !_window.AppWindow.IsVisible;
        }
        finally
        {
            _readBatteryPercent = read;
            RefreshBatteryPercent();
        }
    }

    private void RefreshBatteryPercent()
    {
        if (_disposed)
            return;
        var percent = _readBatteryPercent();
        if (percent == _systemBatteryPercent && _displayed is not null && IsRegistered)
            return;
        _systemBatteryPercent = percent;
        Update();
    }

    private int? SystemPercent(BatterySnapshot? snapshot) =>
        snapshot?.Source == BatterySource.Demo ? null : _systemBatteryPercent;

    internal void Update()
    {
        if (_disposed || _tray is null)
            return;
        var preferences = _model.Preferences;
        var snapshot = _model.Overview?.Live?.Snapshot;
        var total = snapshot?.Total;
        var dpi = NotificationArea.TaskbarDpi();
        var dark = SystemDark();
        var systemPercent = SystemPercent(snapshot);
        var percent = systemPercent ?? (total?.Percent is double p && double.IsFinite(p)
            ? (int?)Math.Clamp(Math.Round(p), 0, 100) : null);
        var number = preferences.TrayDisplay switch
        {
            TrayDisplay.Power => total?.PowerW is double watts ? watts.ToString("+0;-0;0", CultureInfo.InvariantCulture) : "–",
            TrayDisplay.Remaining => ShortTime(total?.RemainingSeconds ?? snapshot?.SystemRemainingSeconds),
            TrayDisplay.Charging => ShortTime(total?.ChargingSeconds),
            _ => percent?.ToString(CultureInfo.InvariantCulture) ?? "–"
        };
        var passive = preferences.RichTooltip && !_richUnavailable;
        var rows = _model.TraySummaryRows(systemPercent);
        var hint = string.Join('\n', rows);
        var stale = _model.ConnectionError is not null && (systemPercent is null ||
            preferences.TrayDisplay is TrayDisplay.Power or TrayDisplay.Remaining or TrayDisplay.Charging);
        var state = new IconState(preferences, percent, number, dark, dpi, passive, hint, stale);
        if (!Equals(_displayed, state) || !IsRegistered)
            _displayed = _tray.Update(RenderIcon(state), hint, passive) ? state : null;
        _popup?.UpdateRows(rows);
    }

    internal void PreferencesChanged()
    {
        _popup?.Dispose();
        _popup = null;
        _richUnavailable = false;
        Update();
    }

    private void Receive(TrayAction action)
    {
        if (_disposed)
            return;
        switch (action)
        {
            case TrayAction.Hover when _model.Preferences.RichTooltip && !_richUnavailable:
                _hover.Interval = TimeSpan.FromMilliseconds(_model.Preferences.TooltipDelay);
                _hover.Stop();
                _hover.Start();
                break;
            case TrayAction.Leave:
                _hover.Stop();
                break;
            case TrayAction.Select:
                _hover.Stop();
                _click.Stop();
                _click.Start();
                break;
            case TrayAction.Open:
                _click.Stop();
                _hover.Stop();
                if (_popup?.IsOpen == true)
                    _popup.Hide();
                _window.ShowMain();
                break;
            case TrayAction.Menu:
                _click.Stop();
                _hover.Stop();
                _popup?.Hide();
                Menu();
                break;
            case TrayAction.Restart:
                Update();
                break;
        }
    }

    private void ShowPopup(bool passive)
    {
        if (_disposed || _tray is null || passive && (!_model.Preferences.RichTooltip || _richUnavailable))
            return;
        try
        {
            _popup ??= new(_model, _tray, _window);
            _popup.Show(passive, _model.TraySummaryRows(SystemPercent(_model.Overview?.Live?.Snapshot)));
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _richUnavailable = true;
            _popup?.Dispose();
            _popup = null;
            Update();
            Log.Warning("Rich tray popup unavailable ({ErrorType})", exception.GetType().Name);
            if (!passive)
                _window.ShowPage("Dashboard");
        }
    }

    private async void Menu()
    {
        if (_tray is null)
            return;
        try
        {
            const uint firstPlanCommand = 100;
            var plans = WindowsPowerProfile.GetPlans();
            var choices = plans.Select((plan, index) => new TrayMenuItem(firstPlanCommand + (uint)index,
                plan.Name.Replace("&", "&&", StringComparison.Ordinal), Checked: plan.IsActive)).ToArray();
            var canRecord = _model.ConnectionError is null && _model.Overview is not null;
            var paused = _model.Overview?.Recording.Paused == true;
            var selection = _tray.ShowMenu([
                new(1, _model.Text("Dashboard")),
                new(2, _model.Text(paused ? "ResumeRecording" : "PauseRecording"), canRecord),
                new(5, _model.Text("TrayPowerPlans"), choices.Length > 0, Submenu: choices),
                new(3, _model.Text("Settings")),
                new(0, ""), new(4, _model.Text("ExitDesktop"))
            ]);
            switch (selection)
            {
                case 1: _window.ShowPage("Dashboard"); break;
                case 2: await _window.SetPausedAsync(!paused); break;
                case 3: _window.ShowPage("Settings"); break;
                case 4: _window.Quit(); break;
                case >= firstPlanCommand when selection - firstPlanCommand < plans.Length:
                    var plan = plans[selection - firstPlanCommand];
                    if (!WindowsPowerProfile.TryActivate(plan.Id))
                        _tray.Notify(_model.Text("TrayPowerPlans"), _model.Text("TrayPowerPlanFailed"), warning: true);
                    break;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning("Tray command was unavailable ({ErrorType})", exception.GetType().Name);
            _window.ShowPage("Settings");
        }
    }

    private static bool SystemDark()
    {
        try
        {
            using var registry = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return registry?.GetValue("SystemUsesLightTheme") is not 1;
        }
        catch (UnauthorizedAccessException) { return true; }
    }

    private static string ShortTime(double? seconds)
    {
        if (seconds is not double value || value < 0 || !double.IsFinite(value))
            return "–";
        var minutes = Math.Min(9999, (int)Math.Min(int.MaxValue, Math.Round(value / 60)));
        return minutes >= 60 ? (minutes / 60).ToString(CultureInfo.InvariantCulture) + "h"
            : minutes.ToString(CultureInfo.InvariantCulture) + "m";
    }

    private static byte[] RenderIcon(IconState state)
    {
        var size = Math.Clamp((int)(state.Dpi * 16 / 96), 16, 64);
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 16f);
        var neutral = state.Dark ? new SKColor(246, 249, 249) : new SKColor(31, 42, 44);
        var preferences = state.Preferences;
        var fill = SKColor.Parse(state.Percent <= preferences.CriticalPercent ? preferences.CriticalColor
            : state.Percent <= preferences.WarningPercent ? preferences.WarningColor : preferences.NormalColor);
        var mode = preferences.TrayDisplay;
        if (mode is TrayDisplay.Battery or TrayDisplay.Color or TrayDisplay.Combined)
        {
            var combined = mode == TrayDisplay.Combined;
            var outlineBottom = combined ? 7.5f : 12.5f;
            var outlineTop = combined ? .75f : 3.5f;
            paint.Color = neutral;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.05f;
            canvas.DrawRoundRect(new SKRect(1, outlineTop, 13, outlineBottom), 1.25f, 1.25f, paint);
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawRect(13.6f, outlineTop + 1.75f, 1.2f, outlineBottom - outlineTop - 3.5f, paint);
            paint.Color = mode is TrayDisplay.Battery ? neutral : fill;
            if (state.Percent is int percent)
                canvas.DrawRect(2.4f, outlineTop + 1.4f, 9.2f * percent / 100, outlineBottom - outlineTop - 2.8f, paint);
            if (!combined && state.Percent is not null)
                return Encode(bitmap);
        }

        paint.Color = state.Stale ? neutral.WithAlpha(155) : neutral;
        using var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        using var font = new SKFont(typeface, mode == TrayDisplay.Combined ? 7.1f : 11);
        while (font.MeasureText(state.Number) > 15.5f && font.Size > 5)
            font.Size -= .35f;
        canvas.DrawText(state.Number, 8, mode == TrayDisplay.Combined ? 15.4f : 12.1f, SKTextAlign.Center, font, paint);
        return Encode(bitmap);
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _batteryRefresh.Stop();
        _hover.Stop();
        _click.Stop();
        _popup?.Dispose();
        _tray?.Dispose();
    }

    private sealed record IconState(DesktopPreferences Preferences, int? Percent, string Number, bool Dark, uint Dpi,
        bool Rich, string Hint, bool Stale);
}
