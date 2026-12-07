namespace BatteryHistory.Contracts;

public sealed record DatabaseBackup(string Name, long Bytes, DateTimeOffset SavedAt);
