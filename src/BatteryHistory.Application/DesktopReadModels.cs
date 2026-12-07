using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public sealed record CollectorOverview(Observation? Live, EnergySession? Session, HistoryStatus Database,
    RecordingPreference Recording, string? WriteError, string DataDirectory, string LogDirectory);

public sealed record SessionDetails(EnergySession Session, SessionAnnotation? Annotation);

public sealed record SessionPage(SessionDetails[] Items, bool HasNext);

public interface IDesktopHistory
{
    HistoryCatalog ReadCatalog();
    HistorySeries ReadSeries(DateTimeOffset from, DateTimeOffset until, HistoryMetric metric, string? batteryId, int limit,
        CancellationToken cancellationToken = default);
    SessionPage FindSessions(DateTimeOffset from, DateTimeOffset until, SessionFilter filter, int limit,
        CancellationToken cancellationToken = default);
    SessionDetails? FindSession(Guid id);
    bool SaveAnnotation(Guid id, SessionAnnotation annotation);
}
