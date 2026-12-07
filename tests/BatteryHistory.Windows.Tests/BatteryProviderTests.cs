using System.Security.AccessControl;
using System.Security.Principal;
using BatteryHistory.Domain;

namespace BatteryHistory.Windows.Tests;

public sealed class BatteryProviderTests
{
    [Fact]
    public void NativeSentinelsDoNotBecomeRealMeasurements()
    {
        var reading = BatteryNormalization.Convert(Raw() with
        {
            Capacity = uint.MaxValue, Rate = int.MinValue, Voltage = uint.MaxValue,
            Temperature = uint.MaxValue, Seconds = uint.MaxValue, Cycles = 0
        });

        Assert.Null(reading.PowerW);
        Assert.Null(reading.VoltageV);
        Assert.Null(reading.RemainingWh);
        Assert.Null(reading.CycleCount);
        Assert.Null(reading.TemperatureC);
        Assert.Null(reading.RemainingSeconds);
        Assert.Equal(ChargeState.Discharging, reading.Charge);
    }

    [Fact]
    public void NormalizesMwhMwMvAndTenthsOfKelvin()
    {
        var reading = BatteryNormalization.Convert(Raw());
        Assert.Equal(60.060, reading.RemainingWh);
        Assert.Equal(-32.456, reading.PowerW);
        Assert.Equal(15.902, reading.VoltageV);
        Assert.Equal(25.05, reading.TemperatureC!.Value, 8);
        Assert.Equal(0.75 * 100 + 0.075, reading.Percent!.Value, 8);
    }

    [Fact]
    public void RelativeReadingsCanExposeRatiosButHaveNoAbsolutePowerOrEnergy()
    {
        var reading = BatteryNormalization.Convert(Raw() with { Relative = true });
        Assert.NotNull(reading.Percent);
        Assert.Null(reading.PowerW);
        Assert.Null(reading.RemainingWh);
        Assert.Null(reading.DesignWh);
        Assert.Null(reading.CurrentA);
    }

    [Fact]
    public void AccessPolicyRequiresMatchingLocalOperator()
    {
        var owner = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);
        var user = new SecurityIdentifier("S-1-5-21-1-2-3-1001");
        var other = new SecurityIdentifier("S-1-5-21-1-2-3-1002");
        var security = CollectorPipe.Security(owner, user);
        var rules = security.GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<System.IO.Pipes.PipeAccessRule>().ToArray();

        Assert.True(CollectorPipe.MayRead(user, user, network: false));
        Assert.False(CollectorPipe.MayRead(user, user, network: true));
        Assert.False(CollectorPipe.MayRead(other, user, network: false));
        Assert.False(CollectorPipe.MayRead(null, user, network: false));
        Assert.DoesNotContain(rules, rule => other.Equals(rule.IdentityReference));
        Assert.Contains(rules, rule => rule.AccessControlType == AccessControlType.Deny &&
            new SecurityIdentifier(WellKnownSidType.NetworkSid, null).Equals(rule.IdentityReference));
        Assert.NotEqual(CollectorPipe.Name(user, "development"), CollectorPipe.Name(other, "development"));
    }

    private static RawBattery Raw() => new("test", BatterySource.WindowsBattery, false, 60060, 80000, 85000,
        -32456, 15902, 10, 2982, 666, 2, null, null, null);
}
