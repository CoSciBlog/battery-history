using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public interface IHardwareProvider
{
    HardwareProvider Kind { get; }
    HardwareFrame Read(DateTimeOffset utc, CancellationToken token);
}

public interface IHardwareHistory
{
    TelemetryPreferences ReadPreferences();
    void SavePreferences(TelemetryPreferences preferences);
    void WriteHardware(HardwareFrame frame, double intervalSeconds);
    HardwareEvent[] ReadHardwareEvents(DateTimeOffset from, DateTimeOffset until, int limit);
    HistorySeries ReadHardwareSeries(DateTimeOffset from, DateTimeOffset until, HardwareSeriesQuery query, int limit,
        CancellationToken token);
}
