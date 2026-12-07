using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using Serilog;

namespace BatteryHistory.Desktop;

internal sealed class DesktopExtras : IDisposable
{
    private readonly MainWindow _window;
    private readonly ShellViewModel _model;
    private readonly BatteryNotifications _notices = new();
    private readonly GlobalOverlayShortcut _shortcut;
    private readonly PresentMonCapture _fps = new();
    private readonly List<BenchmarkPower> _livePower = [];
    private readonly int _windowsSession;
    private MonitorSurface? _widget;
    private MonitorSurface? _overlay;
    private DateTimeOffset _widgetAt;
    private DateTimeOffset _overlayAt;
    private DateTimeOffset _hardwareAt;
    private DateTimeOffset _sessionCheck;
    private Guid? _lastSession;
    private (DateTimeOffset? Capture, bool Connected)? _lastNoticeState;
    private bool _widgetWanted;
    private bool _overlayWanted;
    private bool _working;
    private bool _disposed;

    internal DesktopExtras(MainWindow window, ShellViewModel model)
    {
        _window = window;
        _model = model;
        _shortcut = new(WinRT.Interop.WindowNative.GetWindowHandle(window),
            () => window.DispatcherQueue.TryEnqueue(() => Toggle(overlay: true)));
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        _windowsSession = process.SessionId;
    }

    internal bool IsRequested(bool overlay) => overlay ? _overlayWanted : _widgetWanted;
    internal bool ShortcutAvailable { get; private set; }
    internal string? FpsError => _fps.Error;

    internal void Start()
    {
        Configure();
        Set(false, _model.Preferences.Widget.StartVisible);
        Set(true, _model.Preferences.Overlay.StartVisible);
    }

    internal void Configure()
    {
        ShortcutAvailable = _shortcut.Configure(_model.Preferences.Overlay.Hotkey);
        _widget?.Configure(_model.Preferences.Widget);
        _overlay?.Configure(_model.Preferences.Overlay);
    }

    internal void Toggle(bool overlay) => Set(overlay, !IsRequested(overlay));

    internal async Task<bool> VerifySurfacesAsync()
    {
        Set(false, true);
        Log.Information("Widget shown");
        await Task.Delay(150);
        Set(true, true);
        Log.Information("Overlay shown");
        await Task.Delay(150);
        var showing = _widget?.VerifyNativeWindow() == true && _overlay?.VerifyNativeWindow() == true;
        Set(false, false);
        Set(true, false);
        return showing && _widget?.IsShowing == false && _overlay?.IsShowing == false;
    }

    private void Set(bool overlay, bool show)
    {
        if (_disposed)
            return;
        var settings = overlay ? _model.Preferences.Overlay : _model.Preferences.Widget;
        if (overlay)
            _overlayWanted = show;
        else
            _widgetWanted = show;

        var surface = overlay ? _overlay : _widget;
        if (show && surface is null)
        {
            try
            {
                surface = new MonitorSurface(_model, overlay, settings, preference => _window.SaveSurfacePlacement(overlay, preference),
                    () => SurfaceClosed(overlay));
                if (overlay)
                    _overlay = surface;
                else
                    _widget = surface;
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                SurfaceClosed(overlay);
                Log.Warning("Floating display is unavailable ({Type})", exception.GetType().Name);
            }
        }
        surface?.SetVisibility(show);
    }

    private void SurfaceClosed(bool overlay)
    {
        if (overlay)
        {
            _overlay = null;
            _overlayWanted = false;
        }
        else
        {
            _widget = null;
            _widgetWanted = false;
        }
    }

    internal async Task UpdateAsync(CancellationToken token)
    {
        if (_disposed || _working || token.IsCancellationRequested)
            return;
        _working = true;
        try
        {
            var now = DateTimeOffset.UtcNow;
            var overview = _model.Overview;
            var connected = _model.ConnectionError is null && overview is not null;
            UpdateVisibility(_widget, _widgetWanted, _model.Preferences.Widget, connected);
            UpdateVisibility(_overlay, _overlayWanted, _model.Preferences.Overlay, connected);
            if ((_widget?.IsShowing == true || _overlay?.IsShowing == true) && connected &&
                now - _hardwareAt >= TimeSpan.FromSeconds(15) &&
                VisibleHardwareNeeded())
            {
                _hardwareAt = now;
                await _model.ReadHardwareAsync(token);
            }
            await UpdateFpsAsync(now, connected, overview, token);
            if (_widget?.IsShowing == true && now - _widgetAt >= TimeSpan.FromSeconds(_model.Preferences.Widget.Seconds))
            {
                _widgetAt = now;
                await _widget.RenderAsync(token);
            }
            if (_overlay?.IsShowing == true && now - _overlayAt >= TimeSpan.FromSeconds(_model.Preferences.Overlay.Seconds))
            {
                _overlayAt = now;
                await _overlay.RenderAsync(token);
            }
            var noticeState = (overview?.Live?.Utc, connected);
            if (_lastNoticeState != noticeState || !connected)
            {
                _lastNoticeState = noticeState;
                var ended = connected && overview is not null ? await ClosedSessionAsync(overview, now, token) : null;
                if (_notices.Evaluate(now, overview, connected, _model.Preferences.Notifications, ended) is { } notice)
                    _window.DeliverNotice(notice);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (CollectorUnavailableException) { }
        finally { _working = false; }
    }

    private async Task UpdateFpsAsync(DateTimeOffset now, bool connected, CollectorOverview? latest, CancellationToken token)
    {
        var settings = _model.Preferences.PresentMon;
        if (!settings.Enabled)
        {
            _fps.Update(settings, false);
            ClearLiveFrames();
            _livePower.Clear();
            return;
        }
        var active = connected ? (await _model.RequestAsync<ActiveBenchmarkReply>(new(CollectorProtocol.Version,
            CollectorOperation.ActiveBenchmark), token)).Run : null;
        var forBenchmark = active?.State == BenchmarkState.Running && string.Equals(settings.Target, active.Setup.FpsExecutable,
            StringComparison.OrdinalIgnoreCase);
        _fps.Update(settings, _overlay?.IsShowing == true || forBenchmark);
        var frames = _fps.Drain();
        if (forBenchmark && frames.Length > 0)
        {
            foreach (var group in frames.Chunk(800))
                await _model.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.SubmitBenchmarkFrames,
                    Frames: new(_windowsSession, settings.Target, group)), token);
        }
        if (_overlay?.IsShowing != true)
        {
            ClearLiveFrames();
            _livePower.Clear();
            return;
        }
        if (latest?.Live?.Snapshot is { } snapshot && (_livePower.Count == 0 || _livePower[^1].At < snapshot.CapturedAt))
            _livePower.Add(new(snapshot.CapturedAt, snapshot.Total.PowerW, snapshot.Power == PowerSource.Battery &&
                snapshot.UnavailableInterfaces == 0, snapshot.Batteries.Select(item => item.Id).ToArray()));
        _livePower.RemoveAll(point => now - point.At > TimeSpan.FromSeconds(25));
        var available = _fps.Recent(now);
        if (available.Length < 2)
        {
            ClearLiveFrames();
            return;
        }
        var current = available.Where(frame => frame.At > now.AddSeconds(-2)).ToArray();
        _model.CurrentFps = current.Length < 2 ? null : 1000 / current.Average(frame => frame.Milliseconds);
        _model.CurrentFrameTime = current.LastOrDefault()?.Milliseconds;
        var from = now.AddSeconds(-20);
        var source = latest?.Live?.Snapshot;
        var last = source is null ? null : new BenchmarkBattery(source.CapturedAt, source.Total.Percent, source.Total.RemainingWh,
            source.Total.FullWh, source.Batteries.Select(item => item.Id).ToArray(), source.Power == PowerSource.Battery);
        var window = new BenchmarkRun(Guid.Empty, new("overlay", null, null, null, null, null, null, null), BenchmarkState.Running,
            from, now, last, last, [new(from, now)]);
        _model.LiveFrames = BenchmarkAnalysis.Summarize(window, _livePower, available, 20).Frames;
    }

    private void ClearLiveFrames()
    {
        _model.LiveFrames = null;
        _model.CurrentFps = null;
        _model.CurrentFrameTime = null;
    }

    private bool VisibleHardwareNeeded() =>
        _widget?.IsShowing == true && _model.Preferences.Widget.Fields(false).Any(IsHardware) ||
        _overlay?.IsShowing == true && _model.Preferences.Overlay.Fields(true).Any(IsHardware);

    private static bool IsHardware(SurfaceField field) => field is SurfaceField.Cpu or SurfaceField.Gpu or SurfaceField.Ram
        or SurfaceField.Vram or SurfaceField.CpuTemperature or SurfaceField.GpuTemperature;

    private static void UpdateVisibility(MonitorSurface? surface, bool wanted, SurfacePreferences settings, bool connected) =>
        surface?.SetVisibility(wanted && (!settings.HideWhenOffline || connected));

    private async Task<EnergySession?> ClosedSessionAsync(CollectorOverview state, DateTimeOffset now, CancellationToken token)
    {
        var current = state.Session?.Id;
        if (!_model.Preferences.Notifications.Any(rule => rule.Enabled &&
            rule.Event is BatteryNotification.SessionEnded or BatteryNotification.StandbyDrain))
        {
            _lastSession = current;
            return null;
        }
        if (_lastSession is not Guid last || current == last || now - _sessionCheck < TimeSpan.FromSeconds(10))
        {
            _lastSession ??= current;
            return null;
        }
        _lastSession = current;
        _sessionCheck = now;
        return (await _model.RequestAsync<SessionDetails>(new(CollectorProtocol.Version,
            CollectorOperation.SessionDetails, SessionId: last), token)).Session;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _shortcut.Dispose();
        _fps.Dispose();
        _widget?.CloseSurface();
        _overlay?.CloseSurface();
    }
}
