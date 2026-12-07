namespace BatteryHistory.Domain;

public enum BatterySource { WindowsBattery, Wmi, SystemPowerStatus, Demo }
public enum BatteryPresence { Unknown, Absent, Present }
public enum PowerSource { Unknown, Battery, External }
public enum ChargeState { Unknown, Idle, Charging, Discharging, Mixed }
[Flags]
public enum DataQuality { Unavailable = 0, Measured = 1, Calculated = 2, Estimated = 4, Reconstructed = 8, Partial = 16, Demo = 32 }

public sealed record BatteryReading(
    string Id,
    BatterySource Source,
    DataQuality Quality,
    string? Manufacturer,
    string? Model,
    string? Chemistry,
    bool RelativeUnits,
    double? Percent,
    double? RemainingWh,
    double? FullWh,
    double? DesignWh,
    double? PowerW,
    double? VoltageV,
    int? CycleCount,
    double? TemperatureC,
    ChargeState Charge,
    double? DriverRemainingSeconds = null)
{
    public double? CurrentA => VoltageV > 0 ? PowerW / VoltageV : null;
    public double? HealthPercent => BatteryMath.Health(FullWh, DesignWh);
    public double? WearPercent => HealthPercent is double health ? Math.Max(0, 100 - health) : null;
    public double? RemainingSeconds => DriverRemainingSeconds ?? BatteryMath.RuntimeSeconds(RemainingWh, -PowerW);
    public double? ChargingSeconds => BatteryMath.RuntimeSeconds(FullWh - RemainingWh, PowerW);
}

public sealed record BatteryTotal(
    double? Percent, double? RemainingWh, double? FullWh, double? DesignWh, double? PowerW,
    DataQuality Quality, ChargeState Charge)
{
    public double? RemainingSeconds => BatteryMath.RuntimeSeconds(RemainingWh, -PowerW);
    public double? ChargingSeconds => BatteryMath.RuntimeSeconds(FullWh - RemainingWh, PowerW);
}

public sealed record BatterySnapshot(
    DateTimeOffset CapturedAt, PowerSource Power, BatteryPresence Presence, BatterySource Source,
    BatteryReading[] Batteries, BatteryTotal Total, int UnavailableInterfaces, double? SystemRemainingSeconds = null);

public static class BatteryMath
{
    public static double? Health(double? full, double? design) => Finite(full) && full > 0 && Finite(design) && design > 0
        ? 100 * full / design : null;

    public static double? RuntimeSeconds(double? energyWh, double? powerW) =>
        Finite(energyWh) && energyWh >= 0 && Finite(powerW) && powerW > 0 ? energyWh / powerW * 3600 : null;

    public static double? EquivalentCycles(double dischargedWh, double? designWh) =>
        Finite(designWh) && designWh > 0 && double.IsFinite(dischargedWh) && dischargedWh >= 0 ? dischargedWh / designWh : null;

    public static double? AveragePower(double netWh, double coveredSeconds) =>
        coveredSeconds > 0 && double.IsFinite(coveredSeconds) && double.IsFinite(netWh) ? netWh * 3600 / coveredSeconds : null;

    public static BatteryTotal Aggregate(IReadOnlyCollection<BatteryReading> batteries, double? systemPercent,
        bool incomplete, ChargeState fallbackCharge = ChargeState.Unknown)
    {
        if (batteries.Count == 0)
        {
            return new(systemPercent, null, null, null, null,
                systemPercent.HasValue ? DataQuality.Measured | DataQuality.Partial : DataQuality.Unavailable, fallbackCharge);
        }

        var remaining = CompleteSum(batteries, battery => battery.RemainingWh, incomplete);
        var full = CompleteSum(batteries, battery => battery.FullWh, incomplete);
        var design = CompleteSum(batteries, battery => battery.DesignWh, incomplete);
        var rate = CompleteSum(batteries, battery => battery.PowerW, incomplete);
        var percent = remaining >= 0 && full > 0 ? Math.Clamp(100 * remaining.Value / full.Value, 0, 100)
            : systemPercent ?? (!incomplete && batteries.Count == 1 ? batteries.First().Percent : null);
        var charge = CombineChargeStates(batteries);
        var quality = DataQuality.Calculated;
        if (remaining is null || full is null || design is null || rate is null || incomplete)
            quality |= DataQuality.Partial;
        return new(percent, remaining, full, design, rate, quality, charge);
    }

    public static EnergyAmount Integrate(double? startWatts, double? endWatts, double seconds, double maximumSeconds)
    {
        if (!Finite(startWatts) || !Finite(endWatts) || !double.IsFinite(seconds) || seconds <= 0 || seconds > maximumSeconds)
            return default;

        var start = startWatts.GetValueOrDefault();
        var end = endWatts.GetValueOrDefault();
        var hours = seconds / 3600;
        if (start >= 0 && end >= 0)
            return new((start + end) / 2 * hours, 0, seconds);
        if (start <= 0 && end <= 0)
            return new(0, -(start + end) / 2 * hours, seconds);

        var positive = Math.Max(start, end);
        var negative = -Math.Min(start, end);
        return new(positive * (positive / (positive + negative)) * hours / 2,
            negative * (negative / (positive + negative)) * hours / 2, seconds);
    }

    private static double? CompleteSum(IReadOnlyCollection<BatteryReading> batteries,
        Func<BatteryReading, double?> select, bool incomplete)
    {
        if (incomplete)
            return null;
        var sum = 0d;
        foreach (var battery in batteries)
        {
            var value = select(battery);
            if (!Finite(value))
                return null;
            sum += value.GetValueOrDefault();
        }

        return sum;
    }

    private static ChargeState CombineChargeStates(IEnumerable<BatteryReading> batteries)
    {
        var states = batteries.Select(battery => battery.Charge).ToHashSet();
        if (states.Contains(ChargeState.Mixed) ||
            (states.Contains(ChargeState.Charging) && states.Contains(ChargeState.Discharging)))
            return ChargeState.Mixed;
        if (states.Contains(ChargeState.Charging))
            return ChargeState.Charging;
        if (states.Contains(ChargeState.Discharging))
            return ChargeState.Discharging;
        return states.Contains(ChargeState.Unknown) ? ChargeState.Unknown : ChargeState.Idle;
    }

    private static bool Finite(double? value) => value.HasValue && double.IsFinite(value.Value);
}

public readonly record struct EnergyAmount(double ChargedWh, double DischargedWh, double CoveredSeconds);
