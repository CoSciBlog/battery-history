using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public interface IReportArchive
{
    ImportOutcome SaveReport(BatteryReportHeader header, IReadOnlyList<ReportReading> rows, DateTimeOffset now);
    ImportedReport[] ReadReports(int limit);
    ReportReading[] ReadReportRows(Guid id, int offset, int limit);
}
