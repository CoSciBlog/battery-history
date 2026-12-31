namespace BatteryHistory.Domain;

public enum MachinePowerState { Awake, Sleeping, ModernStandby, Hibernate, Off, Unknown }
public enum SessionPhase { Unknown, Awake, OnBattery, Charging, OnMains, Sleeping, ModernStandby, Hibernate, Off }
public enum PowerEvent
{
    None, AcChanged, Suspend, ModernStandby, Hibernate, Resume, Shutdown, CollectorStopped, Manual,
    RecordingPaused, RecordingResumed
}
public enum BootKind { Unknown, Cold, FastStartup, Resume }
public enum SessionReason
{
    Started, PowerChanged, BatteryChanged, ChargeChanged, Suspend, Resume, Shutdown, CollectorStopped, Manual,
    BootChanged, Interrupted, RecordingPaused, RecordingResumed
}

public sealed record MachineStatus(string? BootId, DateTimeOffset? BootAt, long UptimeMilliseconds,
    MachinePowerState State, BootKind BootKind = BootKind.Unknown, bool UnexpectedBoot = false);

public sealed record Observation(BatterySnapshot Snapshot, MachineStatus Machine, PowerEvent Event = PowerEvent.None,
    bool CaptureHealth = false, bool IncludeSample = true)
{
    public DateTimeOffset Utc => Snapshot.CapturedAt;
}

public sealed record SystemSession(Guid Id, string? BootId, DateTimeOffset StartedAt, DateTimeOffset? EndedAt,
    long LastUptimeMilliseconds, BootKind BootKind, SessionReason? EndReason = null);

public sealed record EnergySession(
    Guid Id, Guid SystemId, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, MachinePowerState Machine,
    PowerSource Power, BatteryPresence Presence, ChargeState Charge, string[] BatteryIds,
    SessionReason BeginReason, SessionReason? EndReason, double? StartPercent, double? EndPercent,
    double? StartWh, double? EndWh, double? DesignWh)
{
    public double ElapsedSeconds { get; init; }
    public double ActiveSeconds { get; init; }
    public double StandbySeconds { get; init; }
    public double ChargedWh { get; init; }
    public double DischargedWh { get; init; }
    public double CoveredSeconds { get; init; }
    public double? PeakChargeW { get; init; }
    public double? PeakDischargeW { get; init; }
    public int Gaps { get; init; }
    public DataQuality Quality { get; init; }

    public double? PercentChange => EndPercent - StartPercent;
    public double? AverageW => BatteryMath.AveragePower(ChargedWh - DischargedWh, CoveredSeconds);
    public double? EnergyPerHourWh => BatteryMath.AveragePower(DischargedWh,
        CoveredSeconds > 0 ? CoveredSeconds : Quality.HasFlag(DataQuality.Reconstructed) ? StandbySeconds : 0);
    public double? EstimatedFullRuntimeSeconds { get; init; }
    public bool HasEnergy() => CoveredSeconds > 0 ||
        Quality.HasFlag(DataQuality.Reconstructed) && StartWh.HasValue && EndWh.HasValue;
    public double? EquivalentCycles => HasEnergy()
        ? BatteryMath.EquivalentCycles(DischargedWh, DesignWh) : null;
    public double? CoveragePercent => ElapsedSeconds > 0 ? 100 * CoveredSeconds / ElapsedSeconds : null;

    public SessionPhase GetPhase() => GetPhase(Machine, Power, Charge);

    public static SessionPhase GetPhase(MachinePowerState machine, PowerSource power, ChargeState charge) => machine switch
    {
        MachinePowerState.Awake => power switch
        {
            PowerSource.Battery => SessionPhase.OnBattery,
            PowerSource.External => charge is ChargeState.Charging or ChargeState.Mixed ? SessionPhase.Charging : SessionPhase.OnMains,
            _ => SessionPhase.Awake
        },
        MachinePowerState.Sleeping => SessionPhase.Sleeping,
        MachinePowerState.ModernStandby => SessionPhase.ModernStandby,
        MachinePowerState.Hibernate => SessionPhase.Hibernate,
        MachinePowerState.Off => SessionPhase.Off,
        _ => SessionPhase.Unknown
    };
}

public sealed record MeasurementGap(DateTimeOffset StartedAt, DateTimeOffset EndedAt, double Seconds, string Reason);
public sealed record RecorderCheckpoint(Observation Last, SystemSession System, EnergySession? Current);

public sealed record RecordedObservation(Observation Observation, RecorderCheckpoint Checkpoint,
    SystemSession[] ClosedSystems, EnergySession[] Sessions, MeasurementGap[] Gaps, bool ClockChanged = false);
