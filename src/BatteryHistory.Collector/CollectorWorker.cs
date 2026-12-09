using System.Threading.Channels;
using BatteryHistory.Application;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BatteryHistory.Collector;

internal sealed partial class CollectorWorker(ILogger<CollectorWorker> logger, StoragePaths paths, IHistoryStore store,
    IBatteryProvider batteries, ISystemStatusProvider system, IPowerEvents powerEvents, TimeProvider clock,
    RecordingOptions options, CollectorRuntime runtime, RecordingControl control) : BackgroundService
{
    private FileStream? _writerLease;
    private RecorderCheckpoint? _checkpoint;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(paths.Data);
        _writerLease = new FileStream(Path.Combine(paths.Data, "collector.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        try
        {
            store.Initialize();
            _checkpoint = store.ReadCheckpoint();
            return base.StartAsync(cancellationToken);
        }
        catch
        {
            _writerLease.Dispose();
            _writerLease = null;
            throw;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);
        var buffer = Channel.CreateBounded<Observation>(new BoundedChannelOptions(options.BufferCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait, SingleReader = true, SingleWriter = true
        });
        using var producerStop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var drain = new CancellationTokenSource();
        using var shutdown = stoppingToken.Register(() => drain.CancelAfter(TimeSpan.FromSeconds(12)));
        var producer = ProduceAsync(buffer.Writer, producerStop.Token, drain.Token);
        var writer = WriteAsync(buffer.Reader, drain.Token);
        try
        {
            if (await Task.WhenAny(producer, writer).ConfigureAwait(false) == writer && !producer.IsCompleted)
            {
                await drain.CancelAsync().ConfigureAwait(false);
                await producerStop.CancelAsync().ConfigureAwait(false);
            }
            await Task.WhenAll(producer, writer).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            if (drain.IsCancellationRequested)
                LogWriterError(logger, "shutdown-timeout");
        }
        catch
        {
            runtime.FatalError = true;
            throw;
        }
    }

    private async Task ProduceAsync(ChannelWriter<Observation> output, CancellationToken stoppingToken,
        CancellationToken drainToken)
    {
        var recording = control.Value;
        using var schedule = new PeriodicTimer(TimeSpan.FromSeconds(recording.SampleSeconds), clock);
        var state = MachinePowerState.Awake;
        BatterySnapshot? last = null;
        long? sampledHealthAt = null;
        var shutdownRecorded = false;
        try
        {
            using var subscription = powerEvents.Subscribe(signal =>
            {
                if (signal == PowerEvent.Shutdown)
                    runtime.SystemShutdown = true;
                runtime.Signals.Writer.TryWrite(signal);
            });
            last = await batteries.ReadAsync(stoppingToken).ConfigureAwait(false);
            runtime.Live = new(last, system.Read(state));
            if (!recording.Paused)
            {
                var resuming = _checkpoint?.Last.Event == PowerEvent.RecordingPaused;
                await output.WriteAsync(new(last, runtime.Live.Machine,
                    resuming ? PowerEvent.RecordingResumed : PowerEvent.None, CaptureHealth: true), stoppingToken).ConfigureAwait(false);
            }
            else if (_checkpoint?.Current is not null)
            {
                await output.WriteAsync(new(last, runtime.Live.Machine, PowerEvent.RecordingPaused, IncludeSample: false),
                    stoppingToken).ConfigureAwait(false);
            }
            sampledHealthAt = clock.GetTimestamp();
            var timer = schedule.WaitForNextTickAsync(stoppingToken).AsTask();
            var events = runtime.Signals.Reader.ReadAsync(stoppingToken).AsTask();
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.WhenAny(timer, events).ConfigureAwait(false);
                var signal = PowerEvent.None;
                if (events.IsCompleted)
                {
                    signal = await events.ConfigureAwait(false);
                    events = runtime.Signals.Reader.ReadAsync(stoppingToken).AsTask();
                }
                else
                {
                    if (!await timer.ConfigureAwait(false))
                        break;
                    timer = schedule.WaitForNextTickAsync(stoppingToken).AsTask();
                }

                var nextState = signal switch
                {
                    PowerEvent.Suspend when state == MachinePowerState.Awake => MachinePowerState.Sleeping,
                    PowerEvent.ModernStandby when state is MachinePowerState.Awake or MachinePowerState.Sleeping => MachinePowerState.ModernStandby,
                    PowerEvent.Hibernate when state != MachinePowerState.Off => MachinePowerState.Hibernate,
                    PowerEvent.Resume when state != MachinePowerState.Off => MachinePowerState.Awake,
                    PowerEvent.Shutdown => MachinePowerState.Off,
                    _ => state
                };
                var preference = control.Value;
                var changed = preference.Paused != recording.Paused;
                if (preference.SampleSeconds != recording.SampleSeconds)
                    schedule.Period = TimeSpan.FromSeconds(preference.SampleSeconds);
                recording = preference;
                if (!changed && (signal == PowerEvent.None && state != MachinePowerState.Awake ||
                    signal == PowerEvent.Resume && state == MachinePowerState.Awake ||
                    signal is PowerEvent.Suspend or PowerEvent.Hibernate or PowerEvent.ModernStandby && state == nextState))
                    continue;

                state = nextState;
                var includeSample = state == MachinePowerState.Awake || signal == PowerEvent.AcChanged;
                var frame = includeSample
                    ? await batteries.ReadAsync(stoppingToken).ConfigureAwait(false)
                    : last with { CapturedAt = clock.GetUtcNow() };
                var captureHealth = includeSample && (
                    clock.GetElapsedTime(sampledHealthAt.Value) >= TimeSpan.FromSeconds(options.HealthSeconds) ||
                    !last.Batteries.Select(battery => battery.Id).SequenceEqual(frame.Batteries.Select(battery => battery.Id)));
                if (captureHealth)
                    sampledHealthAt = clock.GetTimestamp();
                var machine = system.Read(state);
                runtime.Live = new(frame, machine, signal, captureHealth, includeSample);
                if (changed || !recording.Paused)
                {
                    var recordedSignal = changed
                        ? recording.Paused ? PowerEvent.RecordingPaused : PowerEvent.RecordingResumed : signal;
                    await output.WriteAsync(new(frame, machine, recordedSignal, captureHealth && !recording.Paused,
                        includeSample && !recording.Paused), stoppingToken).ConfigureAwait(false);
                    shutdownRecorded = recordedSignal == PowerEvent.Shutdown;
                }
                last = frame;
                if (state == MachinePowerState.Off)
                    break;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            try
            {
                if (!recording.Paused && last is not null && !shutdownRecorded && stoppingToken.IsCancellationRequested)
                {
                    var shutdown = runtime.SystemShutdown;
                    await output.WriteAsync(new(last with { CapturedAt = clock.GetUtcNow() },
                        system.Read(shutdown ? MachinePowerState.Off : state),
                        shutdown ? PowerEvent.Shutdown : PowerEvent.CollectorStopped, IncludeSample: false),
                        drainToken).ConfigureAwait(false);
                }
            }
            finally
            {
                output.TryComplete();
            }
        }
    }

    private async Task WriteAsync(ChannelReader<Observation> input, CancellationToken cancellationToken)
    {
        var engine = new SessionEngine(options, _checkpoint);
        var pending = new List<RecordedObservation>(options.BatchSize);
        while (true)
        {
            using var heartbeat = new CancellationTokenSource(TimeSpan.FromSeconds(options.HeartbeatSeconds), clock);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, heartbeat.Token);
            try
            {
                if (!await input.WaitToReadAsync(wait.Token).ConfigureAwait(false))
                    break;
                if (input.TryRead(out var first))
                {
                    pending.Add(engine.Record(first));
                    if (first.Event == PowerEvent.None && !input.Completion.IsCompleted)
                        await Task.Delay(TimeSpan.FromMilliseconds(150), clock, cancellationToken).ConfigureAwait(false);
                    while (pending.Count < options.BatchSize && input.TryRead(out var next))
                        pending.Add(engine.Record(next));
                }
            }
            catch (OperationCanceledException) when (heartbeat.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
            }

            var delay = 1;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    store.WriteBatch(pending, clock.GetUtcNow());
                    runtime.WriteError = null;
                    pending.Clear();
                    break;
                }
                catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
                {
                    if (runtime.WriteError is null || delay == 1)
                        LogWriterError(logger, exception.GetType().Name);
                    runtime.WriteError = exception is SqliteException sqlite ? $"sqlite-{sqlite.SqliteErrorCode}" : "storage-unavailable";
                    await Task.Delay(TimeSpan.FromSeconds(delay), clock, cancellationToken).ConfigureAwait(false);
                    delay = Math.Min(30, delay * 2);
                }
            }
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _writerLease?.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Collector host started")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recording storage is unavailable ({ErrorType})")]
    private static partial void LogWriterError(ILogger logger, string errorType);
}
