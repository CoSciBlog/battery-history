using BatteryHistory.Contracts;

namespace BatteryHistory.Application.Tests;

public sealed class BenchmarkTests
{
    [Fact]
    public void ComputesPresentStatisticsAndSameIntervalBatteryEfficiency()
    {
        var start = DateTimeOffset.UtcNow;
        var end = start.AddSeconds(50);
        var battery = new BenchmarkBattery(start, 80, 40, 50, ["pack"], true);
        var run = new BenchmarkRun(Guid.NewGuid(), new("A", null, "Game", null, null, 15, null, null),
            BenchmarkState.Completed, start, end, battery, battery with { CapturedAt = end }, [new(start, end)]);
        var frames = Enumerable.Range(1, 2000).Select(index => new PresentFrame(start.AddMilliseconds(index * 20), 20)).ToArray();
        var watts = Enumerable.Range(0, 11).Select(index => new BenchmarkPower(start.AddSeconds(index * 5), -10, true, ["pack"])).ToArray();
        var result = BenchmarkAnalysis.Summarize(run, watts, frames, 6);
        Assert.True(result.Comparable);
        Assert.Equal(10, result.AverageBatteryW);
        Assert.Equal(10 * 50d / 3600, result.DischargedWh!.Value, 8);
        Assert.Equal(50, result.Frames!.AverageFps);
        Assert.Equal(50, result.Frames.OnePercentLowFps);
        Assert.Equal(20, result.Frames.P99Milliseconds);
        Assert.Equal(5, result.Frames.BatteryFpsPerWatt!.Value, 5);
        var noAlignment = watts.Select(item => item with { OnBattery = false }).ToArray();
        Assert.Null(BenchmarkAnalysis.Summarize(run, noAlignment, frames, 6).Frames!.BatteryFpsPerWatt);
    }

    [Fact]
    public void ExcludesPausesAndUnknownOrMixedBatteryIntervals()
    {
        var start = DateTimeOffset.UtcNow;
        var end = start.AddSeconds(50);
        var battery = new BenchmarkBattery(start, 50, 25, 50, ["pack"], true);
        var run = new BenchmarkRun(Guid.NewGuid(), new("B", null, null, null, null, null, null, null), BenchmarkState.Completed,
            start, end, battery, battery, [new(start, start.AddSeconds(10)), new(end.AddSeconds(-10), end)]);
        var watts = new[] { new BenchmarkPower(start, -10, true, ["pack"]),
            new(start.AddSeconds(10), -10, true, ["other"]), new(end.AddSeconds(-10), null, true, ["pack"]),
            new(end, -10, true, ["pack"]) };
        var result = BenchmarkAnalysis.Summarize(run, watts, [new(start.AddSeconds(25), 16)], 12);
        Assert.Equal(20, run.ActiveSeconds);
        Assert.False(result.Comparable);
        Assert.Null(result.DischargedWh);
        Assert.Null(result.Frames);
    }

    [Fact]
    public void ReadsOfficialPresentMonV1QpcColumnsAndFiltersRequestedExecutable()
    {
        var epoch = DateTimeOffset.UtcNow;
        var reader = new PresentMonCsv(epoch, 1000000, 100000);
        Assert.Null(reader.Parse("Application,ProcessID,SwapChainAddress,TimeInSeconds,msBetweenPresents,QPCTime", "game.exe"));
        Assert.True(reader.HasHeader);
        var reading = reader.Parse("game.exe,19,0x001,0.2,12.5,1020000", "game.exe");
        Assert.NotNull(reading);
        Assert.Equal(epoch.AddMilliseconds(200), reading.Value.Frame.At);
        Assert.Equal(12.5, reading.Value.Frame.Milliseconds);
        Assert.Null(reader.Parse("other.exe,63,0x002,0.4,99,1040000", "game.exe"));
        Assert.Null(reader.Parse("game.exe,19,0x001,0.4,NaN,1040000", "game.exe"));
    }
}
