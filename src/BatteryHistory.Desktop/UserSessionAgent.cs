using System.Diagnostics;
using BatteryHistory.Contracts;
using BatteryHistory.Windows;
using Microsoft.UI.Dispatching;
using Serilog;

namespace BatteryHistory.Desktop;

internal sealed class UserSessionAgent(CollectorPipeClient client) : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<HardwareProvider, DateTimeOffset> _due = [];
    private readonly ForegroundActivity _foreground = new();
    private DisplayStateNotifications? _display;
    private int _displayDirty;
    private Mutex? _instance;
    private int _foregroundReady;
    private bool _disposed;

    internal bool Start(DispatcherQueue dispatcher, string instance, nint window = 0)
    {
        _instance = new Mutex(true, "Local\\BatteryHistory.SessionAgent." + instance.ToUpperInvariant(), out var created);
        if (!created)
        {
            _instance.Dispose();
            _instance = null;
            return false;
        }
        if (window != 0)
            _display = new(window, () => Interlocked.Exchange(ref _displayDirty, 1));
        _ = RunAsync(dispatcher, _stop.Token);
        return true;
    }

    private async Task RunAsync(DispatcherQueue dispatcher, CancellationToken token)
    {
        if (!Environment.UserInteractive)
            return;
        using var host = Process.GetCurrentProcess();
        var session = host.SessionId;
        if (session < 1)
            return;
        WindowsProcessProvider? processes = null;
        var nextProcesses = DateTimeOffset.MinValue;
        var tracking = false;
        var generation = (Guid?)null;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var response = await client.RequestAsync(new(CollectorProtocol.Version, CollectorOperation.TelemetryPreferences),
                    token).ConfigureAwait(false);
                var settings = response.ReadData<TelemetryPreferences>();
                var wantTracking = settings is { TrackApplications: true, ApplicationGeneration: not null };
                var requestedGeneration = settings?.ApplicationGeneration;
                if (wantTracking != tracking || wantTracking && requestedGeneration != generation)
                {
                    tracking = wantTracking;
                    generation = requestedGeneration;
                    Volatile.Write(ref _foregroundReady, 0);
                    dispatcher.TryEnqueue(() => ChangeForeground(wantTracking));
                    processes?.Dispose();
                    processes = null;
                    nextProcesses = default;
                }
                if (settings is not null)
                {
                    var current = DateTimeOffset.UtcNow;
                    var frames = new List<HardwareFrame>(3);
                    var changed = Interlocked.Exchange(ref _displayDirty, 0) != 0;
                    if (Due(settings, HardwareProvider.Display, current) || changed && settings.For(HardwareProvider.Display).Enabled)
                    {
                        var frame = await Task.Run(() => WindowsDisplayProvider.Read(current), token).ConfigureAwait(false);
                        if (_display?.On is int state)
                            frame = frame with { Values = [.. frame.Values, new(HardwareMetric.DisplayOn, "", state)] };
                        frames.Add(frame);
                    }
                    var bluetooth = Due(settings, HardwareProvider.Bluetooth, current);
                    var mobile = Due(settings, HardwareProvider.Wwan, current);
                    if (bluetooth || mobile)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(4));
                        try
                        {
                            frames.AddRange(await Task.Run(() => WindowsRadioProvider.ReadAsync(current, bluetooth, mobile, timeout.Token),
                                timeout.Token).ConfigureAwait(false));
                        }
                        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
                    }

                    ProcessObservation[]? activity = null;
                    var observed = DateTimeOffset.UtcNow;
                    if (tracking && current >= nextProcesses)
                    {
                        processes ??= new();
                        var timed = Volatile.Read(ref _foregroundReady) != 0 ? _foreground.Take() : [];
                        var sampler = processes;
                        nextProcesses = observed.AddSeconds(settings.ProcessSeconds);
                        activity = await Task.Run(() => sampler.Read(observed, session, settings.ProcessSeconds * 2,
                            settings.For(HardwareProvider.Gpu).Enabled, settings.For(HardwareProvider.Vram).Enabled, timed, token),
                            token).ConfigureAwait(false);
                    }
                    if (frames.Count > 0 || activity is { Length: > 0 })
                    {
                        var request = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.SubmitInteractive,
                            Interactive: new(new(session, true, observed), [.. frames], activity, settings.ApplicationGeneration));
                        await client.RequestAsync(request, token).ConfigureAwait(false);
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(settings is null ? 12 : 5), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException
            or System.Runtime.InteropServices.COMException)
        {
            Log.Warning("Interactive telemetry unavailable ({Type})", exception.GetType().Name);
        }
        finally { processes?.Dispose(); }
    }

    private void ChangeForeground(bool enabled)
    {
        if (_disposed)
            return;
        _foreground.Dispose();
        Volatile.Write(ref _foregroundReady, enabled && _foreground.Start() ? 1 : 0);
    }

    private bool Due(TelemetryPreferences settings, HardwareProvider provider, DateTimeOffset now)
    {
        var option = settings.For(provider);
        if (!option.Enabled)
        {
            _due.Remove(provider);
            return false;
        }
        if (_due.TryGetValue(provider, out var next) && now < next && next - now <= TimeSpan.FromMinutes(6))
            return false;
        _due[provider] = now.AddSeconds(option.Seconds);
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stop.Cancel();
        _stop.Dispose();
        _foreground.Dispose();
        _display?.Dispose();
        _instance?.ReleaseMutex();
        _instance?.Dispose();
    }
}
