using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public sealed class SessionEngine(RecordingOptions options, RecorderCheckpoint? checkpoint = null)
{
    private RecorderCheckpoint? _previous = checkpoint;
    private bool _recovering = checkpoint is not null;
    private int _confirmations;

    public RecordedObservation Record(Observation observation)
    {
        var old = _previous;
        var machine = observation.Machine;
        var oldFrame = old?.Last;
        var newBoot = oldFrame is not null && BootChanged(oldFrame.Machine, machine);
        var system = old?.System;
        var afterShutdown = system?.EndReason == SessionReason.Shutdown;
        var closedSystems = new List<SystemSession>(1);
        var sessions = new List<EnergySession>(2);
        var gaps = new List<MeasurementGap>(1);
        var elapsed = oldFrame is null || newBoot ? 0
            : Math.Max(0, (machine.UptimeMilliseconds - oldFrame.Machine.UptimeMilliseconds) / 1000d);
        var clockChanged = oldFrame is not null && !newBoot &&
            Math.Abs((observation.Utc - oldFrame.Utc).TotalSeconds - elapsed) > 5;
        var current = old?.Current;
        var batteries = observation.Snapshot.Batteries.Select(battery => battery.Id).Order(StringComparer.Ordinal).ToArray();

        if (system is null || newBoot || system.EndedAt.HasValue)
        {
            var startedAt = machine.BootAt is DateTimeOffset boot && boot <= observation.Utc ? boot : observation.Utc;
            if (system is not null && oldFrame is not null)
            {
                if (system.EndedAt is null)
                    closedSystems.Add(system with { EndedAt = oldFrame.Utc,
                        EndReason = machine.UnexpectedBoot ? SessionReason.Interrupted : SessionReason.BootChanged });
                if (current is not null)
                    sessions.Add(Close(current, oldFrame, newBoot ? SessionReason.BootChanged : SessionReason.Interrupted));
                if (startedAt < oldFrame.Utc || afterShutdown && startedAt == oldFrame.Utc)
                    startedAt = observation.Utc;
                var bootGap = startedAt - oldFrame.Utc;
                if (bootGap > TimeSpan.Zero)
                {
                    gaps.Add(new(oldFrame.Utc, startedAt, bootGap.TotalSeconds, afterShutdown ? "shutdown" : "boot-gap"));
                    if (afterShutdown)
                    {
                        var off = new EnergySession(Guid.NewGuid(), system.Id, oldFrame.Utc, startedAt,
                            MachinePowerState.Off, PowerSource.Unknown, BatteryPresence.Unknown, ChargeState.Unknown, [],
                            SessionReason.Shutdown, SessionReason.BootChanged, null, null, null, null, null)
                        { ElapsedSeconds = bootGap.TotalSeconds, Quality = DataQuality.Reconstructed | DataQuality.Partial };
                        sessions.Add(observation.IncludeSample && machine.State == MachinePowerState.Awake
                            ? ShutdownBatteryChange.Apply(off, oldFrame.Snapshot, observation.Snapshot) : off);
                    }
                }
            }

            system = new(Guid.NewGuid(), machine.BootId, startedAt, null, machine.UptimeMilliseconds, machine.BootKind);
            if ((newBoot || afterShutdown) && startedAt < observation.Utc && machine.State == MachinePowerState.Awake)
            {
                var startupSeconds = (observation.Utc - startedAt).TotalSeconds;
                sessions.Add(new(Guid.NewGuid(), system.Id, startedAt, observation.Utc, MachinePowerState.Awake,
                    PowerSource.Unknown, BatteryPresence.Unknown, ChargeState.Unknown, [], SessionReason.BootChanged,
                    SessionReason.Started, null, null, null, null, null)
                { ElapsedSeconds = startupSeconds, ActiveSeconds = startupSeconds, Quality = DataQuality.Reconstructed | DataQuality.Partial });
            }
            current = null;
        }
        else if (_recovering && oldFrame is not null)
        {
            if (current is not null)
                sessions.Add(Close(current, oldFrame, SessionReason.Interrupted));
            if (elapsed > 0 && observation.Event != PowerEvent.RecordingResumed)
                gaps.Add(new(oldFrame.Utc, observation.Utc, elapsed, "collector-restart"));
            current = null;
        }

        _recovering = false;
        system = system with { LastUptimeMilliseconds = machine.UptimeMilliseconds };
        var power = observation.Snapshot.Power == PowerSource.Unknown && current is not null
            ? current.Power : observation.Snapshot.Power;
        var charge = Debounce(current, observation, power);
        var reason = Reason(current, observation, power, charge, newBoot || afterShutdown);
        var ending = observation.Event is PowerEvent.Shutdown or PowerEvent.CollectorStopped or PowerEvent.RecordingPaused;

        if (observation.Event == PowerEvent.RecordingResumed && !newBoot && oldFrame is not null && observation.Utc > oldFrame.Utc)
            gaps.Add(new(oldFrame.Utc, observation.Utc, elapsed, "recording-paused"));

        if (current is not null && oldFrame is not null)
        {
            // Windows can announce a generic suspend just before reporting the specific sleep mode.
            if (current.Machine == MachinePowerState.Sleeping && current.ElapsedSeconds + elapsed <= 2 &&
                observation.Event is PowerEvent.ModernStandby or PowerEvent.Hibernate)
            {
                current = current with { Machine = machine.State };
                reason = null;
            }
            current = Accumulate(current, oldFrame, observation, elapsed, batteries, reason, gaps);
            if (reason is SessionReason boundary)
            {
                sessions.Add(Close(current, observation, boundary));
                current = null;
            }
        }

        if (ending)
        {
            if (observation.Event == PowerEvent.Shutdown)
                system = system with { EndedAt = observation.Utc, EndReason = SessionReason.Shutdown };
        }
        else if (current is null)
        {
            var snapshot = observation.Snapshot;
            current = new(Guid.NewGuid(), system.Id, observation.Utc, null, machine.State, power, snapshot.Presence,
                charge, batteries, reason ?? SessionReason.Started, null, snapshot.Total.Percent, snapshot.Total.Percent,
                snapshot.Total.RemainingWh, snapshot.Total.RemainingWh, snapshot.Total.DesignWh)
            { Quality = snapshot.Total.Quality };
        }

        if (current is not null)
            sessions.Add(current);
        _previous = new(observation, system, current);
        return new(observation, _previous, [.. closedSystems], [.. sessions], [.. gaps], clockChanged);
    }

    private ChargeState Debounce(EnergySession? current, Observation sample, PowerSource power)
    {
        var charge = sample.Snapshot.Total.Charge;
        if (current is null || current.Power != power || current.Machine != sample.Machine.State)
        {
            _confirmations = 0;
            return charge;
        }

        if (power != PowerSource.External || current.Machine != MachinePowerState.Awake || charge == ChargeState.Unknown ||
            current.GetPhase() == EnergySession.GetPhase(sample.Machine.State, power, charge))
        {
            _confirmations = 0;
            return current.Charge;
        }

        return ++_confirmations >= options.ChargeConfirmations ? charge : current.Charge;
    }

    private static SessionReason? Reason(EnergySession? current, Observation sample, PowerSource power,
        ChargeState charge, bool newBoot)
    {
        if (sample.Event == PowerEvent.Shutdown)
            return SessionReason.Shutdown;
        if (sample.Event == PowerEvent.CollectorStopped)
            return SessionReason.CollectorStopped;
        if (sample.Event == PowerEvent.Manual)
            return SessionReason.Manual;
        if (sample.Event == PowerEvent.RecordingPaused)
            return SessionReason.RecordingPaused;
        if (sample.Event == PowerEvent.RecordingResumed)
            return SessionReason.RecordingResumed;
        if (newBoot)
            return SessionReason.BootChanged;
        if (current is null)
            return null;
        if (current.Machine != sample.Machine.State)
            return sample.Machine.State == MachinePowerState.Awake ? SessionReason.Resume : SessionReason.Suspend;
        if (current.Machine != MachinePowerState.Awake)
            return null;
        if (current.Power != power)
            return SessionReason.PowerChanged;
        if (current.GetPhase() != EnergySession.GetPhase(sample.Machine.State, power, charge))
            return SessionReason.ChargeChanged;
        return null;
    }

    private EnergySession Accumulate(EnergySession session, Observation previous, Observation current, double elapsed,
        string[] ids, SessionReason? boundary, List<MeasurementGap> gaps)
    {
        var sleeping = session.Machine is MachinePowerState.Sleeping or MachinePowerState.ModernStandby or MachinePowerState.Hibernate;
        var knownPacks = previous.Snapshot.UnavailableInterfaces == 0 && current.Snapshot.UnavailableInterfaces == 0 &&
            previous.Snapshot.Presence != BatteryPresence.Unknown && current.Snapshot.Presence != BatteryPresence.Unknown;
        var samePacks = previous.Snapshot.Batteries.Select(battery => battery.Id).Order(StringComparer.Ordinal).SequenceEqual(ids);
        var matching = ids.Length > 0 && knownPacks && samePacks;
        var energy = default(EnergyAmount);
        var quality = session.Quality | current.Snapshot.Total.Quality;
        var charged = session.ChargedWh;
        var discharged = session.DischargedWh;
        var peakCharge = session.PeakChargeW;
        var peakDischarge = session.PeakDischargeW;
        var gapCount = session.Gaps;

        var standbyBoundary = current.Event == PowerEvent.Resume;
        if (sleeping && matching && standbyBoundary && session.BatteryIds.SequenceEqual(ids) &&
            current.Snapshot.Total.RemainingWh is double after && session.StartWh is double before)
        {
            charged += Math.Max(0, after - before);
            discharged += Math.Max(0, before - after);
            quality |= DataQuality.Reconstructed;
        }
        else if (elapsed > 0 && !sleeping && (current.Event is PowerEvent.None or PowerEvent.AcChanged or PowerEvent.Manual))
        {
            var powerTransition = boundary is SessionReason.PowerChanged or SessionReason.ChargeChanged;
            if (!powerTransition && matching && elapsed <= options.MaximumGapSeconds)
            {
                var oldById = previous.Snapshot.Batteries.ToDictionary(battery => battery.Id, StringComparer.Ordinal);
                if (current.Snapshot.Batteries.All(battery => battery.PowerW.HasValue && oldById[battery.Id].PowerW.HasValue))
                {
                    foreach (var battery in current.Snapshot.Batteries)
                    {
                        var result = BatteryMath.Integrate(oldById[battery.Id].PowerW, battery.PowerW, elapsed, options.MaximumGapSeconds);
                        energy = new(energy.ChargedWh + result.ChargedWh, energy.DischargedWh + result.DischargedWh, elapsed);
                    }

                    var rates = current.Snapshot.Batteries.Select(battery => battery.PowerW.GetValueOrDefault()).ToArray();
                    peakCharge = Math.Max(peakCharge ?? 0, rates.Where(rate => rate > 0).Sum());
                    peakDischarge = Math.Max(peakDischarge ?? 0, -rates.Where(rate => rate < 0).Sum());
                }
            }

            if (energy.CoveredSeconds == 0 && (previous.Snapshot.Presence != BatteryPresence.Absent ||
                current.Snapshot.Presence != BatteryPresence.Absent))
            {
                gaps.Add(new(previous.Utc, current.Utc, elapsed, elapsed > options.MaximumGapSeconds
                    ? "sampling-gap" : powerTransition ? "power-transition" : "missing-or-incomparable-measurement"));
                gapCount++;
                quality |= DataQuality.Partial;
            }
        }
        else if (sleeping && elapsed > 0 && standbyBoundary)
        {
            gaps.Add(new(previous.Utc, current.Utc, elapsed, "standby-unmeasured"));
            gapCount++;
            quality |= DataQuality.Partial;
        }

        var elapsedTotal = session.ElapsedSeconds + elapsed;
        var covered = session.CoveredSeconds + energy.CoveredSeconds;
        var dischargeTotal = discharged + energy.DischargedWh;
        var changedPacks = boundary is null && current.Snapshot.UnavailableInterfaces == 0 &&
            current.Snapshot.Presence != BatteryPresence.Unknown && !session.BatteryIds.SequenceEqual(ids);
        var fullRuntime = session.GetPhase() == SessionPhase.OnBattery && covered > 0
            ? BatteryMath.RuntimeSeconds(current.Snapshot.Total.FullWh, BatteryMath.AveragePower(dischargeTotal, covered)) : null;
        return session with
        {
            BatteryIds = changedPacks && ids.Any(id => !session.BatteryIds.Contains(id, StringComparer.Ordinal))
                ? session.BatteryIds.Union(ids, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray() : session.BatteryIds,
            DesignWh = changedPacks ? null : session.DesignWh,
            EndPercent = current.Snapshot.Total.Percent,
            EndWh = current.Snapshot.Total.RemainingWh,
            ElapsedSeconds = elapsedTotal,
            ActiveSeconds = session.ActiveSeconds + (session.Machine == MachinePowerState.Awake ? elapsed : 0),
            StandbySeconds = session.StandbySeconds + (sleeping ? elapsed : 0),
            ChargedWh = charged + energy.ChargedWh,
            DischargedWh = dischargeTotal,
            CoveredSeconds = covered,
            PeakChargeW = peakCharge,
            PeakDischargeW = peakDischarge,
            Gaps = gapCount,
            Quality = quality,
            EstimatedFullRuntimeSeconds = fullRuntime
        };
    }

    private static bool BootChanged(MachineStatus previous, MachineStatus current) =>
        current.UptimeMilliseconds < previous.UptimeMilliseconds ||
        (previous.BootId is not null && current.BootId is not null && previous.BootId != current.BootId);

    private static EnergySession Close(EnergySession session, Observation sample, SessionReason reason) =>
        session with { EndedAt = sample.Utc, EndReason = reason };
}
