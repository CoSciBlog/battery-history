namespace BatteryHistory.Contracts;

public enum ForecastBasis { Instant, Minute1, Minutes5, Minutes15, Minutes30, Minutes60, CurrentSession, ComparableHistory, Scenario, Charging }
public enum EstimateConfidence { Low, Moderate, High }

public sealed record RuntimeEstimate(ForecastBasis Basis, double TypicalSeconds, double MinimumSeconds, double MaximumSeconds,
    double? PowerW, double CoveragePercent, EstimateConfidence Confidence, int Observations);

public sealed record ForecastReport(int ReservePercent, RuntimeEstimate[] Estimates, RuntimeEstimate? Charging,
    string? ScenarioCategory = null);

public sealed record PeriodStatistics(double ActiveSeconds, double BatterySeconds, double ExternalSeconds, double ChargeSeconds,
    double StandbySeconds, double? DischargedWh, double? ChargedWh, double? AverageDischargeW, double? PeakDischargeW,
    double? AverageChargeW, double? PeakChargeW, double? AverageRuntimeSeconds, double? LongestRuntimeSeconds,
    int Charges, int Discharges, double? EquivalentCycles, double? StandbyWhPerHour, int Incomplete, int Comparable,
    int? FirmwareCycles = null, double? FirstHealth = null, double? LastHealth = null);

public sealed record MetricStatistics(double Mean, double Peak, double CoveredSeconds, int Observations);

public sealed record SessionAnalysisData(Guid SessionId, DateTimeOffset Started, DateTimeOffset? Ended,
    double? DurationSeconds, double? StartPercent, double? StartingCapacityWh, double? DesignWh, double? DischargedWh,
    double? AveragePowerW, double? PeakPowerW, double? CoveragePercent, string[] BatteryIds, string? Tags,
    MetricStatistics? Cpu, MetricStatistics? Gpu, MetricStatistics? Ram, MetricStatistics? Vram, MetricStatistics? Brightness,
    MetricStatistics? Refresh, string? PowerProfile, bool? Wifi, bool? Bluetooth, bool? Wwan, double? Health,
    ApplicationSummary[] Applications, HardwareEvent[] Events, ApplicationEvent[]? ApplicationEvents = null);

public enum InsightKind
{
    HighDrain, StandbyDrain, FrequentSpikes, BusyApplications, BackgroundActivity, CapacityChange, SessionDifference,
    BrightnessAssociation, RefreshAssociation, ProfileAssociation
}

public sealed record EnergyInsight(InsightKind Kind, double? First, double? Second, int Observations,
    string? Label = null, string? Comparison = null);

public sealed record EnergyInsights(EnergyInsight[] Items, int ComparedSessions);
