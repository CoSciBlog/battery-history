using BatteryHistory.Application;
using BatteryHistory.Domain;

namespace BatteryHistory.Desktop;

internal sealed record HistoryRuntimeForecast(DateTimeOffset Start, DateTimeOffset End, TimeSpan Remaining)
{
    internal double Hours => (End - Start).TotalHours;

    internal static HistoryRuntimeForecast? FromOverview(CollectorOverview? overview, string? batteryId,
        DateTimeOffset now, DateTimeOffset historyStart)
    {
        if (overview?.Live is not { Machine.State: MachinePowerState.Awake, IncludeSample: true } live)
            return null;

        var sample = live.Snapshot;
        var age = now - sample.CapturedAt;
        var maximumAge = TimeSpan.FromSeconds(Math.Max(30, 2 * overview.Recording.SampleSeconds));
        if (sample.Power != PowerSource.Battery || sample.Presence == BatteryPresence.Absent ||
            sample.CapturedAt < historyStart || age < TimeSpan.Zero || age > maximumAge)
            return null;

        var battery = batteryId is null ? null : Array.Find(sample.Batteries, item => item.Id == batteryId);
        if (batteryId is not null && battery is null)
            return null;
        if ((battery?.Charge ?? sample.Total.Charge) is ChargeState.Charging or ChargeState.Mixed)
            return null;

        var seconds = battery is null ? sample.Total.RemainingSeconds ?? sample.SystemRemainingSeconds
            : battery.RemainingSeconds;
        // A near-zero discharge rate can produce a horizon far outside any useful chart scale.
        if (seconds is not double duration || !double.IsFinite(duration) ||
            duration <= age.TotalSeconds || duration > TimeSpan.FromDays(7).TotalSeconds)
            return null;

        var end = sample.CapturedAt.AddSeconds(duration);
        return new(sample.CapturedAt, end, end - now);
    }
}
