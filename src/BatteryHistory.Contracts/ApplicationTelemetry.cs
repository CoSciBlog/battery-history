namespace BatteryHistory.Contracts;

public enum ApplicationCategory
{
    Gaming, Emulation, ArtificialIntelligence, ImageEditing, VideoEditing, ThreeD, Browser, Office,
    Development, Communication, Multimedia, Synchronization, BackgroundServices, WindowsSystem, Other
}

public enum ApplicationSort { Foreground, Runtime, Cpu, Gpu, Memory, Name }

public sealed record ProcessObservation(int Pid, DateTimeOffset StartedAt, string Executable,
    double ObservedSeconds, double ForegroundSeconds, double? CpuPercent, double? GpuPercent,
    double? MemoryMiB, double? DedicatedGpuMiB, double? ReadKiB, double? WrittenKiB,
    DateTimeOffset? EndedAt = null);

public sealed record ApplicationFilter(string? Search = null, ApplicationCategory? Category = null,
    ApplicationSort Sort = ApplicationSort.Foreground, int Page = 0);

public sealed record ApplicationClassification(long Id, ApplicationCategory Category, string? CustomCategory = null);

public sealed record ApplicationSummary(long Id, string Executable, ApplicationCategory Category, string? CustomCategory,
    double RunningSeconds, double ForegroundSeconds, double? MeanCpu, double? PeakCpu, double? MeanGpu, double? PeakGpu,
    double? MaximumRamMiB, double? MaximumVramMiB, double? ReadKiB, double? WrittenKiB,
    int ProcessCount);

public sealed record ProcessSummary(int Pid, string Executable, DateTimeOffset StartedAt, DateTimeOffset? EndedAt,
    DateTimeOffset LastSeen, int WindowsSession, double ObservedSeconds, double ForegroundSeconds);

public sealed record ApplicationPage(ApplicationSummary[] Items, bool HasNext);

public sealed record ApplicationActivity(DateTimeOffset At, double RunningSeconds, double ForegroundSeconds,
    double? CpuPercent, double? GpuPercent);

public sealed record ApplicationDetails(ProcessSummary[] Processes, ApplicationActivity[] Activity);

public static class ApplicationTelemetryValidation
{
    public static bool IsExecutable(string? name) => name is { Length: > 4 and <= 128 } &&
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.All(character =>
            !char.IsControl(character) && character is not ('/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*'));
}
