using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Desktop;

internal sealed class DesktopNotifications : IDisposable
{
    private readonly MainWindow _window;
    private readonly ShellViewModel _model;
    private readonly BatteryNotifications _notices = new();
    private DateTimeOffset _sessionCheck;
    private Guid? _lastSession;
    private (DateTimeOffset? Capture, bool Connected)? _lastNoticeState;
    private bool _working;
    private bool _disposed;

    internal DesktopNotifications(MainWindow window, ShellViewModel model)
    {
        _window = window;
        _model = model;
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
    }
}
