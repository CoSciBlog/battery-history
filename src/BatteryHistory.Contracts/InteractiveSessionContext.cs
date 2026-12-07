namespace BatteryHistory.Contracts;

public sealed record InteractiveSessionContext(int SessionId, bool IsInteractive, DateTimeOffset ObservedAt);

public sealed record InteractiveTelemetry(InteractiveSessionContext Context, HardwareFrame[] Hardware,
    ProcessObservation[]? Processes = null, Guid? ApplicationGeneration = null);
