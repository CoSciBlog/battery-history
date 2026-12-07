namespace BatteryHistory.Contracts;

public sealed record ApplicationEvent(DateTimeOffset At, string Executable, bool IsStart);
