namespace BatteryHistory.Contracts;

public enum BenchmarkState { Running, Paused, Finalizing, Completed, Interrupted }
public enum BenchmarkAction { Start, Pause, Resume, Finish }

public sealed record BenchmarkSetup(string Name, string? Description, string? Application, string? Tags, string? Notes,
    double? ConfiguredTdpW, string? Graphics, int? FpsLimit, string? FpsExecutable = null)
{
    public bool IsValid() => Name is { Length: > 0 and <= 100 } && !string.IsNullOrWhiteSpace(Name) &&
        Field(Description, 1200) && Field(Application, 128) && Field(Tags, 250) && Field(Notes, 4000) &&
        Field(Graphics, 1200) && (ConfiguredTdpW is null or (>= 1 and <= 500)) &&
        (FpsLimit is null or (>= 1 and <= 1000)) &&
        (FpsExecutable is null || ApplicationTelemetryValidation.IsExecutable(FpsExecutable));

    private static bool Field(string? value, int length) =>
        value is null || value.Length <= length && value.All(character => !char.IsControl(character) || character is '\r' or '\n' or '\t');
}

public sealed record BenchmarkCommand(BenchmarkAction Action, Guid? Id = null, BenchmarkSetup? Setup = null);

public sealed record ActiveBenchmarkReply(BenchmarkRun? Run);

public sealed record BenchmarkBattery(DateTimeOffset CapturedAt, double? Percent, double? RemainingWh, double? FullWh,
    string[] BatteryIds, bool OnBattery);

public sealed record BenchmarkInterval(DateTimeOffset Start, DateTimeOffset? End);

public sealed record PresentFrame(DateTimeOffset At, double Milliseconds);

public sealed record FrameBatch(int WindowsSession, string Executable, PresentFrame[] Frames);

public sealed record FrameStatistics(int Frames, double AverageFps, double MeanMilliseconds, double P95Milliseconds,
    double P99Milliseconds, double OnePercentLowFps, double? BatteryFpsPerWatt, double AlignedSeconds);

public sealed record BenchmarkMetrics(double? DischargedWh, double? AverageBatteryW, double? PeakBatteryW, double? FullRuntimeSeconds,
    double CoveredSeconds, bool Comparable, FrameStatistics? Frames, MetricStatistics? Cpu, MetricStatistics? Gpu,
    MetricStatistics? Ram, MetricStatistics? Vram, double? CpuTemperature, double? GpuTemperature,
    MetricStatistics? Brightness, MetricStatistics? Refresh, string? PowerProfile, bool? Wifi, bool? Bluetooth, bool? Wwan);

public sealed record BenchmarkRun(Guid Id, BenchmarkSetup Setup, BenchmarkState State, DateTimeOffset Started,
    DateTimeOffset? Finished, BenchmarkBattery? StartBattery, BenchmarkBattery? EndBattery, BenchmarkInterval[] Intervals,
    BenchmarkMetrics? Metrics = null)
{
    public double ActiveSeconds => Intervals.Sum(interval => interval.End is DateTimeOffset end
        ? Math.Max(0, (end - interval.Start).TotalSeconds) : 0);
}
