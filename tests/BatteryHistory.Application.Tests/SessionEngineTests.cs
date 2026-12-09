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
    public void SeparatesChargingFromMainsOnlyAfterAStableChange()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var first = engine.Record(Point(0)).Checkpoint.Current!;
        var plugged = engine.Record(Point(5, power: PowerSource.External, state: ChargeState.Idle));
        Assert.Equal(SessionPhase.OnBattery, first.GetPhase());
        Assert.Equal(0, Assert.Single(plugged.Sessions, session => session.Id == first.Id).CoveredSeconds);
        var mains = plugged.Checkpoint.Current!;
        Assert.Equal(SessionPhase.OnMains, mains.GetPhase());
        Assert.Equal(mains.Id, engine.Record(Point(10, power: PowerSource.External, state: ChargeState.Charging)).Checkpoint.Current!.Id);
        Assert.Equal(mains.Id, engine.Record(Point(15, power: PowerSource.External, state: ChargeState.Idle)).Checkpoint.Current!.Id);
        Assert.Equal(mains.Id, engine.Record(Point(20, power: PowerSource.External, state: ChargeState.Charging)).Checkpoint.Current!.Id);
        var charging = engine.Record(Point(25, power: PowerSource.External, state: ChargeState.Charging)).Checkpoint.Current!;
        Assert.Equal(SessionPhase.Charging, charging.GetPhase());
        Assert.Equal(SessionReason.ChargeChanged, charging.BeginReason);
        Assert.Equal(charging.Id, engine.Record(Point(30, power: PowerSource.Unknown, state: ChargeState.Unknown)).Checkpoint.Current!.Id);
        Assert.Equal(charging.Id, engine.Record(Point(35, power: PowerSource.External, state: ChargeState.Idle)).Checkpoint.Current!.Id);
        Assert.Equal(SessionPhase.OnMains,
            engine.Record(Point(40, power: PowerSource.External, state: ChargeState.Idle)).Checkpoint.Current!.GetPhase());
        Assert.Equal(SessionPhase.OnBattery, engine.Record(Point(45)).Checkpoint.Current!.GetPhase());
    }

    [Fact]
    public void BatteryChangesStayInTheSamePhaseWithoutIntegratingAcrossPacks()
    {
        var engine = new SessionEngine(new RecordingOptions());
        var initial = engine.Record(Point(0)).Checkpoint.Current!;
        var absent = Point(5);
        var noBattery = absent.Snapshot with { Presence = BatteryPresence.Absent, Batteries = [],
            Total = BatteryMath.Aggregate([], null, false) };

        var unreadable = noBattery with { Presence = BatteryPresence.Unknown, UnavailableInterfaces = 1 };
        Assert.Equal(initial.Id, engine.Record(absent with { Snapshot = unreadable }).Checkpoint.Current!.Id);
        var removed = engine.Record(Point(10) with { Snapshot = noBattery with { CapturedAt = Epoch.AddSeconds(10) } });
        Assert.Equal(initial.Id, removed.Checkpoint.Current!.Id);
        var changed = engine.Record(Point(15, id: "another"));
        Assert.Equal(initial.Id, changed.Checkpoint.Current!.Id);
        Assert.Equal(["another", "battery"], changed.Checkpoint.Current.BatteryIds);
        Assert.Null(changed.Checkpoint.Current.AverageW);
        Assert.Null(changed.Checkpoint.Current.DesignWh);
    }

    [Fact]
    public void RefinesGenericSleepAndKeepsOnePhaseAcrossPowerChangesWhileAsleep()
    {
        var engine = new SessionEngine(new RecordingOptions());
        engine.Record(Point(0));
        var sleeping = engine.Record(Point(5, machine: MachinePowerState.Sleeping, signal: PowerEvent.Suspend)).Checkpoint.Current!;
        var specific = engine.Record(Point(6, machine: MachinePowerState.Hibernate, signal: PowerEvent.Hibernate)).Checkpoint.Current!;
        Assert.Equal(sleeping.Id, specific.Id);
        Assert.Equal(SessionPhase.Hibernate, specific.GetPhase());
        var plugged = engine.Record(Point(20, machine: MachinePowerState.Hibernate, signal: PowerEvent.AcChanged,
            power: PowerSource.External, state: ChargeState.Charging, remaining: 31));
        Assert.Equal(sleeping.Id, plugged.Checkpoint.Current!.Id);
        var resumed = engine.Record(Point(105, power: PowerSource.External, state: ChargeState.Charging,
            remaining: 32, signal: PowerEvent.Resume));
        var closed = Assert.Single(resumed.Sessions, session => session.Id == sleeping.Id);
        Assert.Equal(100, closed.StandbySeconds);
        Assert.Equal(2, closed.ChargedWh);
        Assert.Equal(SessionPhase.Charging, resumed.Checkpoint.Current!.GetPhase());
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
        var poweredOn = Assert.Single(start.Sessions, session => session.GetPhase() == SessionPhase.Awake);
        Assert.Equal(Epoch.AddSeconds(80), poweredOn.StartedAt);
        Assert.Equal(Epoch.AddSeconds(100), poweredOn.EndedAt);
        Assert.Equal(20, poweredOn.ActiveSeconds);
        Assert.Null(poweredOn.AverageW);
        Assert.Equal(SessionPhase.OnBattery, start.Checkpoint.Current!.GetPhase());
        Assert.DoesNotContain(crash.Sessions, session => session.GetPhase() == SessionPhase.Off);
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
