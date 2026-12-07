using System.Threading.Channels;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BatteryHistory.Collector;

internal sealed partial class BenchmarkCoordinator(IBenchmarkStore store, IHistoryStore history, IHardwareHistory hardware, IEnergyAnalysisStore analysis,
    CollectorRuntime runtime, RecordingControl recording, RecordingOptions settings, TimeProvider clock,
    ILogger<BenchmarkCoordinator> logger) : BackgroundService
{
    private readonly object _gate = new();
    private readonly Channel<bool> _changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    { SingleReader = true, FullMode = BoundedChannelFullMode.DropWrite });
    private BenchmarkRun? _active;

    public BenchmarkRun? Active
    {
        get { lock (_gate) return _active; }
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var captured = history.ReadCheckpoint()?.Last.Utc;
        foreach (var run in store.RecoverBenchmarks())
        {
            var last = run.Intervals.LastOrDefault()?.Start ?? run.Started;
            var end = captured is { } at && at >= last && at - run.Started <= TimeSpan.FromHours(24) ? at : last;
            store.SaveBenchmark(Complete(run, end, BenchmarkState.Interrupted, null));
        }
        return base.StartAsync(cancellationToken);
    }

    public BenchmarkRun? Control(BenchmarkCommand command)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var battery = Capture(now);
            var active = _active;
            BenchmarkRun? next = command.Action switch
            {
                BenchmarkAction.Start when active is null && command.Setup is { } setup && setup.IsValid() && !recording.Value.Paused =>
                    new(Guid.NewGuid(), setup, BenchmarkState.Running, now, null, battery, null, [new(now, null)]),
                BenchmarkAction.Pause when active is { State: BenchmarkState.Running } && active.Id == command.Id =>
                    Complete(active, now, BenchmarkState.Paused, battery) with { Finished = null, EndBattery = null },
                BenchmarkAction.Resume when active is { State: BenchmarkState.Paused } && active.Id == command.Id &&
                    active.Intervals.Length < 64 && now - active.Started < TimeSpan.FromHours(24) && !recording.Value.Paused =>
                    active with { State = BenchmarkState.Running, Intervals = [.. active.Intervals, new(now, null)] },
                BenchmarkAction.Finish when active is not null && active.Id == command.Id =>
                    Complete(active, now, BenchmarkState.Finalizing, battery),
                _ => null
            };
            if (next is null)
                return null;
            store.SaveBenchmark(next);
            _active = next.State == BenchmarkState.Finalizing ? null : next;
            _changes.Writer.TryWrite(true);
            return next;
        }
    }

    public bool Submit(FrameBatch batch, int clientSession)
    {
        var now = clock.GetUtcNow();
        if (clientSession <= 0 || batch.WindowsSession != clientSession || !ApplicationTelemetryValidation.IsExecutable(batch.Executable) ||
            batch.Frames is not { Length: > 0 and <= 800 } || batch.Frames.Any(frame => frame is null ||
                frame.At < now.AddMinutes(-2) || frame.At > now.AddSeconds(2) || frame.Milliseconds is not (> 0 and <= 2000)))
            return false;
        lock (_gate)
        {
            if (_active is not { State: BenchmarkState.Running } active || recording.Value.Paused ||
                !string.Equals(active.Setup.FpsExecutable, batch.Executable, StringComparison.OrdinalIgnoreCase))
                return false;
            var interval = active.Intervals[^1];
            if (now - active.Started >= TimeSpan.FromHours(24))
                return false;
            var frames = batch.Frames.Where(frame => frame.At.AddMilliseconds(-frame.Milliseconds) >= interval.Start).ToArray();
            if (frames.Length > 0)
                store.AddBenchmarkFrames(active.Id, frames);
            return true;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (store.NextBenchmarkToFinalize() is { } run)
                {
                    FinalizeRun(run, stoppingToken);
                    continue;
                }
            }
            catch (Exception exception) when (exception is SqliteException or IOException or InvalidOperationException)
            {
                BenchmarkError(logger, exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(10), clock, stoppingToken).ConfigureAwait(false);
                continue;
            }

            var active = Active;
            if (active is not null && clock.GetUtcNow() - active.Started >= TimeSpan.FromHours(24))
                Control(new(BenchmarkAction.Finish, active.Id));
            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            if (active is not null)
                waiting.CancelAfter(TimeSpan.FromSeconds(30));
            try { await _changes.Reader.ReadAsync(waiting.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
        }
    }

    private void FinalizeRun(BenchmarkRun run, CancellationToken token)
    {
        var readings = run.Intervals.SelectMany(interval => store.ReadBenchmarkPower(interval, token)).ToArray();
        var frames = store.ReadBenchmarkFrames(run.Id, token);
        var computed = BenchmarkAnalysis.Summarize(run, readings, frames, settings.MaximumGapSeconds);
        var at = run.Finished ?? run.Started;
        computed = computed with
        {
            Cpu = Metric(HardwareProvider.Cpu, HardwareMetric.CpuUsage), Gpu = Metric(HardwareProvider.Gpu, HardwareMetric.GpuUsage),
            CpuTemperature = Metric(HardwareProvider.Cpu, HardwareMetric.CpuTemperature)?.Mean,
            GpuTemperature = Metric(HardwareProvider.Gpu, HardwareMetric.GpuTemperature)?.Mean,
            Ram = Metric(HardwareProvider.Ram, HardwareMetric.RamUsed), Vram = Metric(HardwareProvider.Vram, HardwareMetric.VramUsed),
            Brightness = Metric(HardwareProvider.Display, HardwareMetric.DisplayBrightness),
            Refresh = Metric(HardwareProvider.Display, HardwareMetric.DisplayRefresh),
            PowerProfile = analysis.ReadHardwareSetting(HardwareProvider.Power, HardwareMetric.PowerScheme, at),
            Wifi = State(HardwareProvider.Wifi, HardwareMetric.Connected),
            Bluetooth = State(HardwareProvider.Bluetooth, HardwareMetric.Enabled), Wwan = State(HardwareProvider.Wwan, HardwareMetric.Connected)
        };
        store.SaveBenchmark(run with { State = run.State == BenchmarkState.Interrupted ? run.State : BenchmarkState.Completed, Metrics = computed });

        bool? State(HardwareProvider provider, HardwareMetric metric) =>
            analysis.ReadHardwareSetting(provider, metric, at) switch { "0" => false, "1" => true, _ => null };

        MetricStatistics? Metric(HardwareProvider provider, HardwareMetric metric)
        {
            var points = run.Intervals.Where(interval => interval.End > interval.Start).SelectMany(interval =>
                hardware.ReadHardwareSeries(interval.Start, interval.End!.Value, new(provider, metric, ""), 12, token).Points).ToArray();
            var coverage = points.Sum(point => point.CoveredSeconds);
            return points.Length == 0 ? null : new(coverage > 0
                ? points.Sum(point => point.Mean * point.CoveredSeconds) / coverage : points.Average(point => point.Mean),
                points.Max(point => point.Maximum), coverage, (int)Math.Min(int.MaxValue, points.Sum(point => (long)point.Count)));
        }
    }

    private BenchmarkBattery? Capture(DateTimeOffset now)
    {
        var frame = runtime.Live?.Snapshot;
        if (frame is null || now - frame.CapturedAt > TimeSpan.FromSeconds(Math.Max(30, recording.Value.SampleSeconds * 2)))
            return null;
        return new(frame.CapturedAt, frame.Total.Percent, frame.Total.RemainingWh, frame.Total.FullWh,
            frame.Batteries.Select(item => item.Id).ToArray(), frame.Power == PowerSource.Battery);
    }

    private static BenchmarkRun Complete(BenchmarkRun run, DateTimeOffset now, BenchmarkState state, BenchmarkBattery? battery)
    {
        var intervals = run.Intervals.ToArray();
        if (intervals.Length > 0 && intervals[^1].End is null)
            intervals[^1] = intervals[^1] with { End = now > intervals[^1].Start ? now : intervals[^1].Start };
        return run with { State = state, Intervals = intervals, Finished = now, EndBattery = battery };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Benchmark finalization deferred ({Type})")]
    private static partial void BenchmarkError(ILogger logger, string type);
}
