using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public interface IBatteryProvider
{
    ValueTask<BatterySnapshot> ReadAsync(CancellationToken cancellationToken);
}

public interface ISystemStatusProvider
{
    MachineStatus Read(MachinePowerState state);
}

public interface IPowerEvents
{
    IDisposable Subscribe(Action<PowerEvent> receive);
}

public interface IHistoryStore
{
    void Initialize();
    RecorderCheckpoint? ReadCheckpoint();
    void WriteBatch(IReadOnlyList<RecordedObservation> batch, DateTimeOffset heartbeat);
    BatterySnapshot[] ReadBatteryHistory(DateTimeOffset from, DateTimeOffset endExclusive, int limit);
    EnergySession[] ReadSessions(DateTimeOffset from, DateTimeOffset endExclusive, int limit);
    SystemSession[] ReadSystemSessions(DateTimeOffset from, DateTimeOffset endExclusive, int limit);
    HistoryStatus GetStatus();
}

public sealed record HistoryStatus(int SchemaVersion, DateTimeOffset? LastHeartbeat, long Samples);

public sealed class RecordingOptions
{
    public int SampleSeconds { get; set; } = 5;
    public int HealthSeconds { get; set; } = 1800;
    public int HeartbeatSeconds { get; set; } = 15;
    public int BatchSize { get; set; } = 12;
    public int BufferCapacity { get; set; } = 120;
    public int MaximumGapSeconds { get; set; } = 20;
    public int ChargeConfirmations { get; set; } = 2;

    public bool IsValid() => SampleSeconds is >= 1 and <= 300 && HealthSeconds >= SampleSeconds &&
        HeartbeatSeconds is >= 1 and <= 300 && BatchSize >= 1 && BufferCapacity >= BatchSize &&
        BufferCapacity <= 4096 && MaximumGapSeconds >= SampleSeconds && MaximumGapSeconds <= 1800 &&
        ChargeConfirmations is >= 1 and <= 10;
}
