namespace BatteryHistory.Contracts;

public enum ReportEntryKind { CapacityHistory, RecentUsage, EnergyInterval, RuntimeEstimate }

public sealed record ReportBattery(string? Manufacturer, string? Chemistry, bool Relative,
    double? DesignWh, double? FullWh, int? Cycles);

public sealed record ReportReading(ReportEntryKind Kind, DateTimeOffset? Start, DateTimeOffset? End,
    double? DesignWh, double? FullWh, double? StartWh, double? EndWh, double? DischargedWh, bool? ExternalPower,
    string? State, double? ActiveSeconds, double? StandbySeconds, double? EstimatedActiveSeconds,
    double? EstimatedStandbySeconds);

public sealed record BatteryReportHeader(DateTimeOffset? Generated, ReportBattery[] Batteries, int Rows, int Skipped);

public sealed record ParsedBatteryReport(BatteryReportHeader Header, ReportReading[] Readings);

public sealed record ImportChunk(Guid StagingId, int Offset, ReportReading[] Readings);

public sealed record ImportOutcome(Guid Id, bool Duplicate, int Rows, DateTimeOffset Imported);

public sealed record ImportedReport(Guid Id, DateTimeOffset Imported, string Source, BatteryReportHeader Header);
