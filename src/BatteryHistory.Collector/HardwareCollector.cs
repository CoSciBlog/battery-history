using System.Collections.Concurrent;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BatteryHistory.Collector;

internal sealed partial class HardwareCollector(IEnumerable<IHardwareProvider> providers, IHardwareHistory store,
    IApplicationHistory applications, CollectorRuntime runtime, RecordingControl recording, TimeProvider clock,
    PipeEndpoint endpoint, ILogger<HardwareCollector> logger) : BackgroundService
{
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<HardwareProvider, HardwareFrame> _live = new();
    private readonly Dictionary<HardwareProvider, DateTimeOffset> _stored = [];
    private HardwareFrame? _mobileRadio;
    private long _networkRevision;
    private TelemetryPreferences _preferences = TelemetryPreferences.Default();

    internal TelemetryPreferences Preferences => Volatile.Read(ref _preferences);
    internal string OperatorKey { get; } = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.Client.Value)));

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var saved = store.ReadPreferences();
        Volatile.Write(ref _preferences, saved with { ApplicationGeneration = Guid.NewGuid() });
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        NetworkAddressChangedEventHandler changed = (_, _) => Interlocked.Increment(ref _networkRevision);
        NetworkChange.NetworkAddressChanged += changed;
        try { await Task.WhenAll(providers.Select(provider => CollectAsync(provider, stoppingToken))).ConfigureAwait(false); }
        finally { NetworkChange.NetworkAddressChanged -= changed; }
    }

    internal HardwareOverview Overview()
    {
        var settings = Preferences;
        var now = clock.GetUtcNow();
        var frames = settings.Providers.Select(item =>
        {
            if (!item.Enabled)
                return new HardwareFrame(item.Provider, now, ProviderAvailability.Disabled, []);
            if (!_live.TryGetValue(item.Provider, out var latest))
                return new(item.Provider, now, ProviderAvailability.Pending, []);
            if (item.Provider is HardwareProvider.Display or HardwareProvider.Bluetooth &&
                now - latest.At > TimeSpan.FromSeconds(Math.Max(60, item.Seconds * 3)))
                return latest with { Status = ProviderAvailability.Unavailable, Values = [] };
            return latest with { Values = latest.Values.Take(128).ToArray() };
        }).ToArray();
        return new(settings, frames);
    }

    internal void UpdatePreferences(TelemetryPreferences settings)
    {
        lock (_gate)
        {
            settings = settings with { ApplicationGeneration = settings.TrackApplications != _preferences.TrackApplications
                ? Guid.NewGuid() : _preferences.ApplicationGeneration };
            store.SavePreferences(settings);
            foreach (var old in _preferences.Providers)
            {
                if (old.Enabled == settings.For(old.Provider).Enabled)
                    continue;
                _live.TryRemove(old.Provider, out _);
                _stored.Remove(old.Provider);
                if (old.Provider == HardwareProvider.Wwan)
                    _mobileRadio = null;
            }
            Volatile.Write(ref _preferences, settings);
        }
    }

    internal bool DeleteApplicationHistory()
    {
        lock (_gate)
        {
            var settings = Preferences with { TrackApplications = false, ApplicationGeneration = Guid.NewGuid() };
            applications.DeleteApplications(OperatorKey, settings);
            Volatile.Write(ref _preferences, settings);
            return true;
        }
    }

    internal void RecordingBoundary()
    {
        lock (_gate)
        {
            _stored.Clear();
            Volatile.Write(ref _preferences, Preferences with { ApplicationGeneration = Guid.NewGuid() });
        }
    }

    internal bool Submit(InteractiveTelemetry submitted, int clientSession)
    {
        var context = submitted.Context;
        var now = clock.GetUtcNow();
        if (context is null || !context.IsInteractive || clientSession <= 0 || context.SessionId != clientSession ||
            context.ObservedAt < now.AddMinutes(-2) || context.ObservedAt > now.AddSeconds(5) ||
            submitted.Hardware is not { Length: <= 3 } ||
            submitted.Hardware.Select(frame => frame?.Provider).Distinct().Count() != submitted.Hardware.Length ||
            submitted.Hardware.Any(frame => !ValidInteractiveFrame(frame, context.ObservedAt)) ||
            submitted.Processes is { Length: > 256 } || submitted.Processes?.Any(process => !ValidProcess(process, context.ObservedAt)) == true)
            return false;
        lock (_gate)
        {
            foreach (var frame in submitted.Hardware)
            {
                if (!Preferences.For(frame.Provider).Enabled)
                    continue;
                var trusted = frame with { Source = frame.Provider == HardwareProvider.Display
                    ? "Windows DisplayConfig/WMI" : "Windows.Devices.Radios" };
                if (trusted.Provider == HardwareProvider.Wwan)
                {
                    _mobileRadio = trusted.Status == ProviderAvailability.Available ? trusted : null;
                    if (_live.TryGetValue(trusted.Provider, out var existing))
                        trusted = existing with { At = trusted.At };
                }
                Publish(trusted, Preferences.For(frame.Provider).Seconds);
            }
            if (submitted.Processes is { Length: > 0 } processes && Preferences.TrackApplications &&
                submitted.ApplicationGeneration == Preferences.ApplicationGeneration && !recording.Value.Paused &&
                runtime.Live?.Machine is { State: MachinePowerState.Awake } machine)
            {
                var boot = machine.BootId ?? machine.BootAt?.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
                applications.WriteProcesses(OperatorKey, boot, clientSession, context.ObservedAt, processes);
            }
        }
        return true;
    }

    private static bool ValidProcess(ProcessObservation? process, DateTimeOffset observed) =>
        process is not null && process.Pid > 0 && process.StartedAt >= DateTimeOffset.UnixEpoch &&
        process.StartedAt <= observed.AddSeconds(1) && (process.EndedAt is null ||
            process.EndedAt >= process.StartedAt && process.EndedAt <= observed.AddSeconds(1)) &&
        ApplicationTelemetryValidation.IsExecutable(process.Executable) && process.ObservedSeconds is >= 0 and <= 240 &&
        process.ForegroundSeconds >= 0 && process.ForegroundSeconds <= process.ObservedSeconds &&
        Bounded(process.CpuPercent, 100) && Bounded(process.GpuPercent, 100) &&
        Bounded(process.MemoryMiB, 16_777_216) && Bounded(process.DedicatedGpuMiB, 16_777_216) &&
        Bounded(process.ReadKiB, 1_000_000_000_000) && Bounded(process.WrittenKiB, 1_000_000_000_000);

    private static bool Bounded(double? value, double max) => value is null || value >= 0 && value <= max;

    private async Task CollectAsync(IHardwareProvider provider, CancellationToken token)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(50 + 80 * (int)provider.Kind), clock, token).ConfigureAwait(false);
        var failures = 0;
        var due = clock.GetTimestamp();
        var network = provider.Kind is HardwareProvider.Wifi or HardwareProvider.Ethernet or HardwareProvider.Wwan;
        var observedRevision = Volatile.Read(ref _networkRevision);
        while (!token.IsCancellationRequested)
        {
            var setting = Preferences.For(provider.Kind);
            if (!setting.Enabled || runtime.Live?.Machine.State is not MachinePowerState.Awake)
            {
                lock (_gate)
                    _stored.Remove(provider.Kind);
                failures = 0;
                due = clock.GetTimestamp();
                await Task.Delay(TimeSpan.FromSeconds(2), clock, token).ConfigureAwait(false);
                continue;
            }

            var delay = TimeSpan.FromSeconds(Math.Min(300, setting.Seconds * Math.Pow(2, Math.Max(0, failures - 1))));
            var revision = Volatile.Read(ref _networkRevision);
            if (network && revision != observedRevision && failures == 0)
                delay = TimeSpan.Zero;
            var remaining = delay - clock.GetElapsedTime(due);
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining < TimeSpan.FromSeconds(2) ? remaining : TimeSpan.FromSeconds(2), clock, token).ConfigureAwait(false);
            if (clock.GetElapsedTime(due) < delay || !Preferences.For(provider.Kind).Enabled)
                continue;
            due = clock.GetTimestamp();
            observedRevision = revision;
            try
            {
                var frame = await Task.Run(() => provider.Read(clock.GetUtcNow(), token), token).ConfigureAwait(false);
                lock (_gate)
                {
                    if (Preferences.For(provider.Kind).Enabled)
                        Publish(frame, setting.Seconds);
                }
                failures = frame.Status == ProviderAvailability.Available ? 0 : Math.Min(failures + 1, 6);
            }
            catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException or
                IOException or SqliteException or InvalidOperationException or NetworkInformationException or
                DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
            {
                if (failures == 0)
                    ProviderError(logger, provider.Kind, exception.GetType().Name);
                failures = Math.Min(failures + 1, 6);
                var unavailable = new HardwareFrame(provider.Kind, clock.GetUtcNow(), ProviderAvailability.Unavailable, []);
                lock (_gate)
                {
                    if (Preferences.For(provider.Kind).Enabled)
                    {
                        _live[provider.Kind] = unavailable;
                        if (failures == 1 && exception is not (SqliteException or IOException) && !recording.Value.Paused)
                        {
                            try { store.WriteHardware(unavailable, 0); }
                            catch (Exception storageError) when (storageError is SqliteException or IOException or UnauthorizedAccessException) { }
                        }
                    }
                }
            }
        }
    }

    private void Publish(HardwareFrame frame, int seconds)
    {
        if (frame.Provider == HardwareProvider.Wwan && frame.Source != "Windows.Devices.Radios")
        {
            var merged = frame.Values.Where(item => item.Metric != HardwareMetric.Enabled && item.Device != "radio");
            if (_mobileRadio is { } radio && frame.At - radio.At <= TimeSpan.FromSeconds(seconds * 3))
                merged = merged.Concat(radio.Values);
            frame = frame with { Values = merged.ToArray() };
        }
        // Keep aggregate and upper-level values first when a machine has many engines or logical processors.
        var bounded = frame with { Values = frame.Values.OrderBy(item => item.Device.Length == 0 ? 0 : 1)
            .ThenBy(item => HardwareMetrics.IsState(item.Metric) ? 0 : 1).Take(256).ToArray() };
        _live[frame.Provider] = bounded;
        if (recording.Value.Paused || runtime.Live?.Machine.State is not MachinePowerState.Awake)
        {
            _stored.Remove(frame.Provider);
            return;
        }

        var elapsed = _stored.TryGetValue(frame.Provider, out var last) ? (frame.At - last).TotalSeconds : 0;
        store.WriteHardware(bounded, elapsed > 0 && elapsed <= seconds * 2 ? elapsed : 0);
        _stored[frame.Provider] = frame.At;
    }

    private static bool ValidInteractiveFrame(HardwareFrame? frame, DateTimeOffset observed) =>
        frame is not null && Enum.IsDefined(frame.Status) && frame.Values is { Length: <= 256 } &&
        Math.Abs((frame.At - observed).TotalSeconds) <= 15 && frame.Values.All(value => value is not null &&
            value.Device is { Length: <= 32 } && value.Device.All(character => char.IsAsciiLetterOrDigit(character) || character == '-') &&
            (value.Number is null || double.IsFinite(value.Number.Value) && Math.Abs(value.Number.Value) <= 10_000_000) &&
            (value.Text is null || value.Text.Length <= 128 && !value.Text.Any(char.IsControl)) &&
            Enum.IsDefined(value.Confidence) && frame.Provider switch
            {
                HardwareProvider.Display => value.Metric is >= HardwareMetric.DisplayCount and <= HardwareMetric.DisplayVariableRefresh
                    or HardwareMetric.DisplayDynamicRefresh,
                HardwareProvider.Bluetooth or HardwareProvider.Wwan => value.Metric is HardwareMetric.InterfaceCount or HardwareMetric.Enabled,
                _ => false
            }) && frame.Provider is HardwareProvider.Display or HardwareProvider.Bluetooth or HardwareProvider.Wwan;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hardware source {Provider} unavailable ({ErrorType})")]
    private static partial void ProviderError(ILogger logger, HardwareProvider provider, string errorType);
}
