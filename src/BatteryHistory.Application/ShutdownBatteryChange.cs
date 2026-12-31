using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public static class ShutdownBatteryChange
{
    // The first reading can be later than Windows boot. Only the net change is observable.
    public static EnergySession Apply(EnergySession off, BatterySnapshot before, BatterySnapshot after)
    {
        if (off.Machine != MachinePowerState.Off || off.BeginReason != SessionReason.Shutdown ||
            before.Presence != BatteryPresence.Present || after.Presence != BatteryPresence.Present ||
            before.UnavailableInterfaces != 0 || after.UnavailableInterfaces != 0 ||
            before.Batteries.Length == 0 || before.Source != after.Source)
            return off;

        var ids = before.Batteries.Select(pack => pack.Id).Order(StringComparer.Ordinal).ToArray();
        if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
            !ids.SequenceEqual(after.Batteries.Select(pack => pack.Id).Order(StringComparer.Ordinal)))
            return off;

        var percent = before.Total.Percent is >= 0 and <= 100 && after.Total.Percent is >= 0 and <= 100;
        var energy = before.Total.RemainingWh is >= 0 and <= double.MaxValue &&
            after.Total.RemainingWh is >= 0 and <= double.MaxValue &&
            before.Batteries.Concat(after.Batteries).All(pack => !pack.RelativeUnits && pack.RemainingWh is >= 0);
        if (!percent && !energy)
            return off;

        var delta = energy ? (after.Total.RemainingWh - before.Total.RemainingWh).GetValueOrDefault() : 0;
        return off with
        {
            BatteryIds = ids,
            Presence = BatteryPresence.Present,
            StartPercent = percent ? before.Total.Percent : null,
            EndPercent = percent ? after.Total.Percent : null,
            StartWh = energy ? before.Total.RemainingWh : null,
            EndWh = energy ? after.Total.RemainingWh : null,
            ChargedWh = Math.Max(0, delta),
            DischargedWh = Math.Max(0, -delta),
            Quality = off.Quality | DataQuality.Reconstructed | DataQuality.Partial
        };
    }
}
