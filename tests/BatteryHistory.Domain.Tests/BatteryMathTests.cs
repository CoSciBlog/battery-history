namespace BatteryHistory.Domain.Tests;

public sealed class BatteryMathTests
{
    [Fact]
    public void UsesCapacityWeightsAndSignedPowerForTwoPacks()
    {
        var result = BatteryMath.Aggregate([Pack("a", 9, 10, 15, ChargeState.Charging),
            Pack("b", 15, 30, -20, ChargeState.Discharging)], null, false);

        Assert.Equal(60, result.Percent);
        Assert.Equal(24, result.RemainingWh);
        Assert.Equal(-5, result.PowerW);
        Assert.Equal(ChargeState.Mixed, result.Charge);
    }

    [Fact]
    public void DoesNotAddRelativeOrMissingQuantities()
    {
        var result = BatteryMath.Aggregate([Pack("a", 9, 10, 0, ChargeState.Idle),
            Pack("b", null, null, null, ChargeState.Unknown) with { RelativeUnits = true, Percent = 50 }], 63, false);

        Assert.Equal(63, result.Percent);
        Assert.Null(result.RemainingWh);
        Assert.Null(result.PowerW);
        Assert.True(result.Quality.HasFlag(DataQuality.Partial));
    }

    [Fact]
    public void ComputesHealthRuntimeAndEquivalentCyclesOnlyWithValidDenominators()
    {
        Assert.Equal(80, BatteryMath.Health(40, 50));
        Assert.Null(BatteryMath.Health(40, 0));
        Assert.Equal(7200, BatteryMath.RuntimeSeconds(30, 15));
        Assert.Null(BatteryMath.RuntimeSeconds(30, 0));
        Assert.Null(BatteryMath.RuntimeSeconds(null, 15));
        Assert.Equal(0.5, BatteryMath.EquivalentCycles(25, 50));
    }

    [Fact]
    public void SplitsEnergyAtZeroAndRejectsSamplingGaps()
    {
        var energy = BatteryMath.Integrate(-10, 10, 36, 36);
        Assert.Equal(0.025, energy.ChargedWh, 8);
        Assert.Equal(0.025, energy.DischargedWh, 8);
        Assert.Equal(36, energy.CoveredSeconds);
        Assert.Equal(default, BatteryMath.Integrate(-10, -10, 37, 36));
        Assert.Equal(default, BatteryMath.Integrate(null, 0, 5, 36));
    }

    [Fact]
    public void AMeasuredZeroIsDifferentFromUnavailablePower()
    {
        Assert.Equal(0, BatteryMath.Aggregate([Pack("a", 5, 10, 0, ChargeState.Idle)], null, false).PowerW);
        Assert.Null(BatteryMath.Aggregate([], null, false).PowerW);
    }

    private static BatteryReading Pack(string id, double? remaining, double? full, double? power, ChargeState charge) =>
        new(id, BatterySource.WindowsBattery, DataQuality.Measured, null, null, null, false,
            remaining * 100 / full, remaining, full, full, power, 10, null, null, charge);
}
