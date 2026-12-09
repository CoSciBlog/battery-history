namespace BatteryHistory.Contracts;

public enum HistoryMetric
{
    Percent, RemainingWh, PowerW, VoltageV, CurrentA, TemperatureC, FullWh, Health, Wear, ChargedWh, DischargedWh,
    EstimatedRuntimeHours, EstimatedChargingHours
}

public enum SessionOrder { Newest, Oldest, Longest, Energy, Power }
public enum SessionKind { All, Charging, Discharging, Standby, External, Off, OnBattery, ActiveCharging, OnMains, Sleep, Hibernate, Awake }

public sealed record SessionFilter(SessionKind Kind = SessionKind.All, SessionOrder Order = SessionOrder.Newest,
    int Page = 0, string? Search = null, double? MinimumMinutes = null, double? MinimumWh = null,
    double? MinimumWatts = null, string? BatteryId = null, double? MinimumChargeWatts = null,
    double? MinimumDischargeWatts = null);

public sealed record SessionAnnotation(string Note, string Tags);

public sealed record HistoryPoint(DateTimeOffset Start, DateTimeOffset At, double Mean, double Minimum, double Maximum,
    int Count, bool BreakBefore, double CoveredSeconds = 0);

public sealed record HistoryMarker(DateTimeOffset At, DateTimeOffset? End, string Kind);

public sealed record HistorySeries(HistoryPoint[] Points, HistoryMarker[] Markers);

public sealed record BatteryIdentity(string Id, string? Manufacturer, string? Model, string? Chemistry,
    DateTimeOffset FirstSeen, DateTimeOffset LastSeen);

public sealed record HistoryCatalog(DateTimeOffset? FirstSample, DateTimeOffset? LastSample, BatteryIdentity[] Batteries);

public sealed record RecordingPreference(bool Paused, int SampleSeconds);
