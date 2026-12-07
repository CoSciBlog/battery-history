using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public interface IBenchmarkStore
{
    BenchmarkRun? GetBenchmark(Guid id);
    BenchmarkRun[] ReadBenchmarks(DateTimeOffset from, DateTimeOffset until, int limit);
    BenchmarkRun[] RecoverBenchmarks();
    BenchmarkRun? NextBenchmarkToFinalize();
    void SaveBenchmark(BenchmarkRun run);
    void AddBenchmarkFrames(Guid run, IReadOnlyList<PresentFrame> frames);
    PresentFrame[] ReadBenchmarkFrames(Guid run, CancellationToken token);
    BenchmarkPower[] ReadBenchmarkPower(BenchmarkInterval interval, CancellationToken token);
}

public sealed record BenchmarkPower(DateTimeOffset At, double? Watts, bool OnBattery, string[] BatteryIds);

public static class BenchmarkAnalysis
{
    public static BenchmarkMetrics Summarize(BenchmarkRun run, IReadOnlyList<BenchmarkPower> readings,
        IReadOnlyList<PresentFrame> frames, int gapSeconds)
    {
        var segments = new List<PowerSpan>();
        var given = run.StartBattery?.BatteryIds.Order(StringComparer.Ordinal).ToArray() ?? [];
        foreach (var range in run.Intervals)
        {
            if (range.End is not DateTimeOffset end)
                continue;
            var samples = readings.Where(item => item.At >= range.Start && item.At <= end).ToArray();
            for (var index = 1; index < samples.Length; index++)
            {
                var a = samples[index - 1];
                var b = samples[index];
                var span = (b.At - a.At).TotalSeconds;
                if (span is <= 0 || span > gapSeconds || !a.OnBattery || !b.OnBattery || given.Length == 0 ||
                    !Matches(a.BatteryIds) || !Matches(b.BatteryIds) || a.Watts is not <= 0 || b.Watts is not <= 0)
                    continue;
                segments.Add(new(a.At, b.At, -a.Watts.Value, -b.Watts.Value));
            }
        }

        var covered = segments.Sum(item => item.Seconds);
        var used = covered > 0 ? segments.Sum(item => item.WattSeconds) / 3600d : (double?)null;
        var average = used.HasValue ? BatteryMath.AveragePower(used.Value, covered) : null;
        var peak = segments.Count > 0 ? segments.Max(item => Math.Max(item.StartW, item.EndW)) : (double?)null;
        var compare = run.State != BenchmarkState.Interrupted && run.ActiveSeconds >= 30 && covered >= run.ActiveSeconds * .8 &&
            run.StartBattery?.OnBattery == true && run.EndBattery?.OnBattery == true &&
            run.EndBattery.BatteryIds.Order(StringComparer.Ordinal).SequenceEqual(given) && average > 0;
        var frameStats = SummarizeFrames(run.Intervals, frames, segments);
        return new(used, average, peak, BatteryMath.RuntimeSeconds(run.StartBattery?.FullWh, average),
            covered, compare, frameStats, null, null, null, null, null, null, null, null, null, null, null, null);

        bool Matches(string[] ids) => ids.Order(StringComparer.Ordinal).SequenceEqual(given);
    }

    private static FrameStatistics? SummarizeFrames(BenchmarkInterval[] ranges, IReadOnlyList<PresentFrame> frames, List<PowerSpan> power)
    {
        var matched = frames.Where(frame => frame.Milliseconds is > 0 and <= 2000 &&
            ranges.Any(range => frame.At.AddMilliseconds(-frame.Milliseconds) >= range.Start && frame.At <= range.End))
            .OrderBy(frame => frame.At).ToArray();
        if (matched.Length < 2)
            return null;
        var sorted = matched.Select(frame => frame.Milliseconds).Order().ToArray();
        var sum = sorted.Sum();
        var fps = matched.Length * 1000d / sum;
        var mean = sum / sorted.Length;
        var slowFrames = Math.Max(1, (int)Math.Ceiling(sorted.Length * .01));
        var oneLow = 1000d / sorted.TakeLast(slowFrames).Average();
        var spans = power.OrderBy(span => span.Start).ToArray();
        var index = 0;
        double wattSeconds = 0, seconds = 0;
        var selected = 0;
        DateTimeOffset? alignedEnd = null;
        foreach (var point in matched)
        {
            var start = point.At.AddMilliseconds(-point.Milliseconds);
            if (start < alignedEnd)
                continue;
            while (index < spans.Length && spans[index].End <= start)
                index++;
            if (index >= spans.Length)
                break;
            var duration = point.Milliseconds / 1000;
            double localWatts = 0, localSeconds = 0;
            for (var part = index; part < spans.Length && spans[part].Start < point.At; part++)
            {
                var span = spans[part];
                var left = start > span.Start ? start : span.Start;
                var right = point.At < span.End ? point.At : span.End;
                if (right <= left)
                    continue;
                var covered = (right - left).TotalSeconds;
                localWatts += (span.WattsAt(left) + span.WattsAt(right)) * covered / 2;
                localSeconds += covered;
            }
            if (localSeconds >= duration * .999)
            {
                wattSeconds += localWatts;
                seconds += localSeconds;
                selected++;
                alignedEnd = point.At;
            }
        }

        // Ratio uses the very same frame intervals in numerator and denominator.
        double? ratio = seconds >= 10 && selected >= 100 && wattSeconds > seconds * .5 ? selected / wattSeconds : null;
        return new(matched.Length, fps, mean, Percentile(sorted, .95), Percentile(sorted, .99), oneLow, ratio, seconds);
    }

    private static double Percentile(double[] sorted, double fraction) => sorted[(int)Math.Ceiling(sorted.Length * fraction) - 1];

    private sealed record PowerSpan(DateTimeOffset Start, DateTimeOffset End, double StartW, double EndW)
    {
        internal double Seconds => (End - Start).TotalSeconds;
        internal double WattSeconds => (StartW + EndW) * Seconds / 2;
        internal double WattsAt(DateTimeOffset at) => StartW + (EndW - StartW) * (at - Start).TotalSeconds / Seconds;
    }
}
