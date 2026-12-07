using BatteryHistory.Domain;

namespace BatteryHistory.Application.Tests;

public sealed class NotificationTests
{
    [Fact]
    public void LowBatteryOnlyRearmsAfterRecoveryAndCooldown()
    {
        var detector = new BatteryNotifications();
        var start = DateTimeOffset.UtcNow;
        NotificationRule[] rules = [new(BatteryNotification.LowCharge, true, 20, 3, 5)];
        BatteryNotice? Evaluate(int seconds, double percent)
        {
            var at = start.AddSeconds(seconds);
            var total = new BatteryTotal(percent, null, null, null, -8, DataQuality.Measured, ChargeState.Discharging);
            var frame = new BatterySnapshot(at, PowerSource.Battery, BatteryPresence.Present, BatterySource.WindowsBattery, [], total, 0);
            var state = new CollectorOverview(new(frame, new(null, null, 0, MachinePowerState.Awake)), null,
                new(7, at, 1), new(false, 5), null, "", "");
            return detector.Evaluate(at, state, true, rules);
        }
        Assert.Equal(BatteryNotification.LowCharge, Evaluate(0, 19)?.Event);
        Assert.Null(Evaluate(60, 21));
        Assert.Null(Evaluate(301, 19));
        Assert.Null(Evaluate(302, 24));
        Assert.Equal(BatteryNotification.LowCharge, Evaluate(303, 19)?.Event);
    }

    [Fact]
    public void DisconnectionMustPersistAndOnlyNotifiesOnce()
    {
        var detector = new BatteryNotifications();
        var start = DateTimeOffset.UtcNow;
        NotificationRule[] rules = [new(BatteryNotification.CollectorOffline, true, 0, 0, 5)];
        Assert.Null(detector.Evaluate(start, null, false, rules));
        Assert.Null(detector.Evaluate(start.AddSeconds(19), null, false, rules));
        Assert.Equal(BatteryNotification.CollectorOffline, detector.Evaluate(start.AddSeconds(21), null, false, rules)?.Event);
        Assert.Null(detector.Evaluate(start.AddMinutes(6), null, false, rules));
    }

    [Fact]
    public void FloatingWindowRemainsOnAvailableWorkArea()
    {
        var lostMonitor = new WindowBounds(3100, -1800, 1120, 790);
        Assert.Equal(new WindowBounds(0, 40, 1000, 760), lostMonitor.Within(new(0, 40, 1000, 760)));
        Assert.Equal(new WindowBounds(-1600, 50, 280, 290),
            new WindowBounds(-1600, 50, 280, 290).Within(new(-1920, 0, 1920, 1040)));
    }
}
