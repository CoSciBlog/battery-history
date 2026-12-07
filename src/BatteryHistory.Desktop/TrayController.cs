using System.Globalization;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using Serilog;
using SkiaSharp;

namespace BatteryHistory.Desktop;

internal sealed class TrayController : IDisposable
{
    private readonly MainWindow _window;
    private readonly ShellViewModel _model;
    private readonly DesktopAutostart _autostart;
    private readonly NotificationArea? _tray;
    private readonly DispatcherQueueTimer _hover;
    private readonly DispatcherQueueTimer _click;
    private TrayPopup? _popup;
    private IconState? _displayed;
    private bool _disposed;
    private bool _richUnavailable;

    internal TrayController(MainWindow window, ShellViewModel model, DesktopAutostart autostart)
    {
        _window = window;
        _model = model;
        _autostart = autostart;
        _hover = window.DispatcherQueue.CreateTimer();
        _hover.IsRepeating = false;
        _hover.Tick += (_, _) => ShowPopup(passive: true);
        _click = window.DispatcherQueue.CreateTimer();
        _click.IsRepeating = false;
        _click.Interval = TimeSpan.FromMilliseconds(NotificationArea.DoubleClickMilliseconds);
        _click.Tick += (_, _) => ShowPopup(passive: false);
        try
        {
            _tray = new(WinRT.Interop.WindowNative.GetWindowHandle(window), action =>
                window.DispatcherQueue.TryEnqueue(() => Receive(action)));
            Update();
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
        var open = _popup?.IsOpen == true && _popup.AppWindow.IsVisible;
        _popup?.Hide();
        return open;
    }

    internal void Update()
    {
        if (_disposed || _tray is null)
            return;
        var preferences = _model.Preferences;
        var snapshot = _model.Overview?.Live?.Snapshot;
        var total = snapshot?.Total;
        var dpi = NotificationArea.TaskbarDpi();
        var dark = SystemDark();
        var percent = total?.Percent is double p ? (int?)Math.Clamp(Math.Round(p), 0, 100) : null;
        var number = preferences.TrayDisplay switch
        {
            TrayDisplay.Power => total?.PowerW is double watts ? watts.ToString("+0;-0;0", CultureInfo.InvariantCulture) : "–",
            TrayDisplay.Remaining => ShortTime(total?.RemainingSeconds ?? snapshot?.SystemRemainingSeconds),
            TrayDisplay.Charging => ShortTime(total?.ChargingSeconds),
            _ => percent?.ToString(CultureInfo.InvariantCulture) ?? "–"
        };
        var passive = preferences.RichTooltip && !_richUnavailable;
        var hint = _model.Format("NativeTooltip", _model.Number(total?.Percent, "%"), _model.Number(total?.PowerW, "W"), _model.StatusText);
        var state = new IconState(preferences, percent, number, dark, dpi, passive, hint, _model.ConnectionError is not null);
        if (!Equals(_displayed, state) || !IsRegistered)
        {
            var bytes = RenderIcon(state);
            _tray.Update(bytes, hint, passive);
            _displayed = state;
        }
        _popup?.RequestUpdate();
    }

    internal void PreferencesChanged()
    {
        _popup?.Close();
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
            _popup.Show(passive);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _richUnavailable = true;
            _popup?.Close();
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
            var canRecord = _model.ConnectionError is null && _model.Overview is not null;
            var paused = _model.Overview?.Recording.Paused == true;
            var selection = _tray.ShowMenu([
                new(1, _model.Text("Dashboard")), new(2, _model.Text("Live")), new(3, _model.Text("CurrentSession")),
                new(4, _model.Text("Statistics")), new(5, _model.Text("Batteries")), new(6, _model.Text("Settings")),
                new(11, _model.Text("DesktopWidget"), Checked: _window.SurfaceRequested(false)),
                new(12, _model.Text("GamingOverlay"), Checked: _window.SurfaceRequested(true)),
                new(0, ""), new(7, _model.Text("Autostart"), Checked: DesktopAutostart.Enabled),
                new(8, _model.Text("PauseRecording"), canRecord && !paused), new(9, _model.Text("ResumeRecording"), canRecord && paused),
                new(0, ""), new(10, _model.Text("ExitDesktop"))
            ]);
            switch (selection)
            {
                case 1: _window.ShowPage("Dashboard"); break;
                case 2: _window.ShowPage("Live"); break;
                case 3: _window.OpenCurrentSession(); break;
                case 4: _window.ShowPage("Statistics"); break;
                case 5: _window.ShowPage("Batteries"); break;
                case 6: _window.ShowPage("Settings"); break;
                case 7: _autostart.Set(!DesktopAutostart.Enabled); break;
                case 8: await _window.SetPausedAsync(true); break;
                case 9: await _window.SetPausedAsync(false); break;
                case 10: _window.Quit(); break;
                case 11: _window.ToggleSurface(false); break;
                case 12: _window.ToggleSurface(true); break;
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
        _hover.Stop();
        _click.Stop();
        _popup?.Close();
        _tray?.Dispose();
    }

    private sealed record IconState(DesktopPreferences Preferences, int? Percent, string Number, bool Dark, uint Dpi,
        bool Rich, string Hint, bool Stale);
}
