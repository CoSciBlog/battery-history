using BatteryHistory.Domain;

namespace BatteryHistory.Application.Tests;

public sealed class SessionEngineTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void RecordsManualAndImmediatePowerBoundaries()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var first = engine.Record(Point(0)).Checkpoint.Current!;
        var manual = engine.Record(Point(5, signal: PowerEvent.Manual));
        Assert.Equal(SessionReason.Manual, Assert.Single(manual.Sessions, session => session.Id == first.Id).EndReason);
        var plugged = engine.Record(Point(10, power: PowerSource.External, state: ChargeState.Charging));
        Assert.Equal(SessionReason.PowerChanged, plugged.Checkpoint.Current!.BeginReason);
        Assert.Equal(PowerSource.External, plugged.Checkpoint.Current.Power);
    }

    [Fact]
    public void DebouncesLoadStateButSwitchesImmediatelyForAnotherPack()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var first = engine.Record(Point(0)).Checkpoint.Current!;
        Assert.Equal(first.Id, engine.Record(Point(5, state: ChargeState.Charging)).Checkpoint.Current!.Id);
        Assert.Equal(first.Id, engine.Record(Point(10)).Checkpoint.Current!.Id);
        Assert.Equal(first.Id, engine.Record(Point(15, state: ChargeState.Charging)).Checkpoint.Current!.Id);
        Assert.Equal(SessionReason.ChargeChanged, engine.Record(Point(20, state: ChargeState.Charging)).Checkpoint.Current!.BeginReason);
        var changed = engine.Record(Point(25, id: "another"));
        Assert.Equal(SessionReason.BatteryChanged, changed.Checkpoint.Current!.BeginReason);
        Assert.Equal("another", Assert.Single(changed.Checkpoint.Current.BatteryIds));
    }

    [Fact]
    public void DistinguishesAbsentBatteryFromAReadError()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var initial = engine.Record(Point(0)).Checkpoint.Current!;
        var absent = Point(5);
        var noBattery = absent.Snapshot with { Presence = BatteryPresence.Absent, Batteries = [],
            Total = BatteryMath.Aggregate([], null, false) };

        var unreadable = noBattery with { Presence = BatteryPresence.Unknown, UnavailableInterfaces = 1 };
        Assert.Equal(initial.Id, engine.Record(absent with { Snapshot = unreadable }).Checkpoint.Current!.Id);
        var removed = engine.Record(Point(10) with { Snapshot = noBattery with { CapturedAt = Epoch.AddSeconds(10) } });
        Assert.Equal(SessionReason.BatteryChanged, removed.Checkpoint.Current!.BeginReason);
        Assert.Equal(BatteryPresence.Absent, removed.Checkpoint.Current.Presence);
        Assert.Null(removed.Checkpoint.Current.AverageW);
    }

    [Theory]
    [InlineData(MachinePowerState.Sleeping, PowerEvent.Suspend)]
    [InlineData(MachinePowerState.ModernStandby, PowerEvent.ModernStandby)]
    [InlineData(MachinePowerState.Hibernate, PowerEvent.Hibernate)]
    public void ReconstructsStandbyWithMatchingPacks(MachinePowerState state, PowerEvent signal)
    {
        var engine = new SessionEngine(new RecordingOptions());
        engine.Record(Point(0));
        var sleeping = engine.Record(Point(5, remaining: 30, machine: state, signal: signal)).Checkpoint.Current!;
        var resumed = engine.Record(Point(105, remaining: 28, signal: PowerEvent.Resume));
        var closed = Assert.Single(resumed.Sessions, session => session.Id == sleeping.Id);
        Assert.Equal(100, closed.StandbySeconds);
        Assert.Equal(2, closed.DischargedWh);
        Assert.True(closed.Quality.HasFlag(DataQuality.Reconstructed));
        Assert.Equal(0, closed.CoveredSeconds);
        Assert.Equal(SessionReason.Resume, resumed.Checkpoint.Current!.BeginReason);
    }

    [Fact]
    public void DoesNotIntegrateLongGapsAndUsesMonotonicTimeThroughClockCorrections()
    {
        var engine = new SessionEngine(new RecordingOptions());
        engine.Record(Point(0));
        var point = Point(5);
        var clockJump = engine.Record(point with { Snapshot = point.Snapshot with { CapturedAt = point.Utc.AddHours(1) } });
        Assert.Equal(5, clockJump.Checkpoint.Current!.CoveredSeconds);
        Assert.True(clockJump.ClockChanged);
        var gap = engine.Record(Point(55));
        Assert.Equal("sampling-gap", Assert.Single(gap.Gaps).Reason);
        Assert.Equal(5, gap.Checkpoint.Current!.CoveredSeconds);
    }

    [Fact]
    public void SeparatelyIntegratesSimultaneousChargeAndDischarge()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var first = Point(0);
        var second = Point(5);
        var packs = first.Snapshot.Batteries.Concat(Point(0, id: "charging", state: ChargeState.Charging)
            .Snapshot.Batteries).ToArray();
        var mixed = first.Snapshot with { Batteries = packs, Total = BatteryMath.Aggregate(packs, null, false) };
        engine.Record(first with { Snapshot = mixed });
        var session = engine.Record(second with
        { Snapshot = mixed with { CapturedAt = second.Utc } }).Checkpoint.Current!;

        Assert.Equal(ChargeState.Mixed, session.Charge);
        Assert.Equal(20 * 5d / 3600, session.ChargedWh, 10);
        Assert.Equal(10 * 5d / 3600, session.DischargedWh, 10);
    }

    [Fact]
    public void ReopensCollectorOnSameBootAndMarksTheUnknownInterval()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var old = engine.Record(Point(0)).Checkpoint;
        var restart = new SessionEngine(new RecordingOptions(), old).Record(Point(50));
        Assert.Equal(old.System.Id, restart.Checkpoint.System.Id);
        Assert.Equal(SessionReason.Interrupted, Assert.Single(restart.Sessions, session => session.Id == old.Current!.Id).EndReason);
        Assert.Equal("collector-restart", Assert.Single(restart.Gaps).Reason);
    }

    [Fact]
    public void SeparatesCrashAndFastStartupFromCollectorRestarts()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var before = engine.Record(Point(0)).Checkpoint;
        var boot = Point(100);
        var crash = new SessionEngine(new RecordingOptions(), before).Record(boot with
        { Machine = boot.Machine with { BootId = "other", UnexpectedBoot = true } });
        Assert.Equal(SessionReason.Interrupted, Assert.Single(crash.ClosedSystems).EndReason);
        Assert.NotEqual(before.System.Id, crash.Checkpoint.System.Id);

        var stop = engine.Record(Point(5, machine: MachinePowerState.Off, signal: PowerEvent.Shutdown)).Checkpoint;
        var start = new SessionEngine(new RecordingOptions(), stop).Record(boot with
        { Machine = boot.Machine with { BootId = "fast", BootAt = Epoch.AddSeconds(80), BootKind = BootKind.FastStartup } });
        Assert.Equal(BootKind.FastStartup, start.Checkpoint.System.BootKind);
        Assert.Equal(75, Assert.Single(start.Sessions, session => session.Machine == MachinePowerState.Off).ElapsedSeconds);
    }

    private static Observation Point(int seconds, string id = "battery", double remaining = 30,
        PowerSource power = PowerSource.Battery, ChargeState state = ChargeState.Discharging,
        MachinePowerState machine = MachinePowerState.Awake, PowerEvent signal = PowerEvent.None)
    {
        BatteryReading[] packs =
        [
            new(id, BatterySource.WindowsBattery, DataQuality.Measured, null, null, null, false,
                2 * remaining, remaining, 50, 55, state == ChargeState.Charging ? 20 : -10, 15, null, null, state)
        ];
        return new(new(Epoch.AddSeconds(seconds), power, BatteryPresence.Present, BatterySource.WindowsBattery,
            packs, BatteryMath.Aggregate(packs, null, false), 0),
            new("boot", Epoch.AddHours(-1), 3600000 + seconds * 1000, machine), signal);
    }
}
