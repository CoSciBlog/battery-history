using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Application;

public interface IEnergyAnalysisStore
{
    EnergySession[] ReadAnalysisSessions(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken token);
    PowerReading[] ReadPowerReadings(DateTimeOffset from, DateTimeOffset until, CancellationToken token);
    string? ReadHardwareSetting(HardwareProvider provider, HardwareMetric metric, DateTimeOffset at);
    (int? Cycles, double? First, double? Last) HealthSummary(DateTimeOffset from, DateTimeOffset until);
    void CompactTelemetry(DateTimeOffset now, RetentionPreference policy, int maximumGapSeconds, CancellationToken token);
}

public sealed record PowerReading(DateTimeOffset At, double Watts);

public static class EnergyAnalysis
{
    public static bool Comparable(EnergySession session) => session.EndedAt.HasValue && session.Power == PowerSource.Battery &&
        session.Charge == ChargeState.Discharging && session.Machine == MachinePowerState.Awake &&
        session.CoveragePercent >= 65 && session.ActiveSeconds >= 600 && session.DischargedWh > 0 &&
        session.BatteryIds.Length > 0 && session.DesignWh > 0;

    public static bool SameBattery(EnergySession session, BatterySnapshot frame) =>
        session.BatteryIds.Order(StringComparer.Ordinal).SequenceEqual(frame.Batteries.Select(item => item.Id).Order(StringComparer.Ordinal)) &&
        session.DesignWh is > 0 and double design && frame.Total.DesignWh is double current && Math.Abs(current - design) / design <= .10;

    public static PeriodStatistics Statistics(IReadOnlyCollection<EnergySession> sessions, DateTimeOffset from, DateTimeOffset until)
    {
        double active = 0, battery = 0, external = 0, charging = 0, standby = 0;
        var incomplete = 0;
        var completed = new List<EnergySession>();
        foreach (var session in sessions)
        {
            var end = session.EndedAt ?? session.StartedAt.AddSeconds(Math.Clamp(session.ElapsedSeconds, 0, 315_576_000));
            var span = (end - session.StartedAt).TotalSeconds;
            if (span <= 0)
                continue;
            var overlap = ((until < end ? until : end) - (from > session.StartedAt ? from : session.StartedAt)).TotalSeconds;
            if (overlap <= 0)
                continue;
            var portion = Math.Clamp(overlap / span, 0, 1);
            active += session.ActiveSeconds * portion;
            standby += session.StandbySeconds * portion;
            if (session.Power == PowerSource.Battery)
                battery += session.ActiveSeconds * portion;
            if (session.Power == PowerSource.External)
                external += session.ActiveSeconds * portion;
            if (session.Charge == ChargeState.Charging)
                charging += session.ActiveSeconds * portion;
            if (portion < .999999 || session.CoveredSeconds < session.ElapsedSeconds * .65)
                incomplete++;
            if (portion >= .999999 && (session.CoveredSeconds > 0 || session.Quality.HasFlag(DataQuality.Reconstructed)))
                completed.Add(session);
        }
        var drained = completed.Where(item => item.CoveredSeconds > 0 && item.DischargedWh > 0).ToArray();
        var charged = completed.Where(item => item.CoveredSeconds > 0 && item.ChargedWh > 0).ToArray();
        var comparable = completed.Where(Comparable).ToArray();
        var reconstructed = completed.Where(item => item.StandbySeconds > 0 && item.Quality.HasFlag(DataQuality.Reconstructed)).ToArray();
        var cycles = completed.Select(item => item.EquivalentCycles).OfType<double>().ToArray();
        return new(active, battery, external, charging, standby, Sum(completed.Select(item => item.DischargedWh)),
            Sum(completed.Select(item => item.ChargedWh)),
            BatteryMath.AveragePower(drained.Sum(item => item.DischargedWh), drained.Sum(item => item.CoveredSeconds)),
            drained.Select(item => item.PeakDischargeW).DefaultIfEmpty().Max(),
            BatteryMath.AveragePower(charged.Sum(item => item.ChargedWh), charged.Sum(item => item.CoveredSeconds)),
            charged.Select(item => item.PeakChargeW).DefaultIfEmpty().Max(),
            comparable.Select(item => item.EstimatedFullRuntimeSeconds).OfType<double>().Select(value => (double?)value).DefaultIfEmpty().Average(),
            comparable.Select(item => (double?)item.ActiveSeconds).DefaultIfEmpty().Max(),
            completed.Count(item => item.Charge == ChargeState.Charging), completed.Count(item => item.Charge == ChargeState.Discharging),
            Sum(cycles), BatteryMath.AveragePower(reconstructed.Sum(item => item.DischargedWh), reconstructed.Sum(item => item.StandbySeconds)),
            incomplete, comparable.Length);
    }

    private static double? Sum(IEnumerable<double> values)
    {
        var sequence = values.ToArray();
        return sequence.Length == 0 ? null : sequence.Sum();
    }

    public static ForecastReport Forecast(BatterySnapshot frame, EnergySession? current, int reserve, IReadOnlyList<PowerReading> measurements,
        IReadOnlyList<EnergySession> history, int gapSeconds, string? scenario = null,
        IReadOnlyCollection<EnergySession>? similarScenario = null)
    {
        var total = frame.Total;
        var usable = total.FullWh is > 0 and double full && total.RemainingWh is double remaining
            ? Math.Max(0, remaining - full * reserve / 100) : (double?)null;
        var results = new List<RuntimeEstimate>();
        RuntimeEstimate? charging = null;
        if (usable.HasValue && frame.Power == PowerSource.Battery && total.Charge != ChargeState.Charging)
        {
            if (total.PowerW is < -0.5 and double watts)
                results.Add(Estimate(ForecastBasis.Instant, usable.Value, -watts, -watts * .65, -watts * 1.35, 0, 1));
            foreach (var (minutes, basis) in new[] { (1, ForecastBasis.Minute1), (5, ForecastBasis.Minutes5),
                (15, ForecastBasis.Minutes15), (30, ForecastBasis.Minutes30), (60, ForecastBasis.Minutes60) })
            {
                var estimate = Recent(basis, frame.CapturedAt, minutes, usable.Value, measurements, gapSeconds, charging: false);
                if (estimate is not null)
                    results.Add(estimate);
            }
            if (current is { CoveragePercent: >= 60, CoveredSeconds: >= 25, DischargedWh: > 0 } &&
                BatteryMath.AveragePower(current.DischargedWh, current.CoveredSeconds) is > 0.5 and double rate)
                results.Add(Estimate(ForecastBasis.CurrentSession, usable.Value, rate, rate * .7,
                    Math.Max(rate * 1.25, current.PeakDischargeW ?? 0), current.CoveragePercent!.Value, 1));
            AddHistorical(results, ForecastBasis.ComparableHistory, history, frame, usable.Value);
            if (scenario is not null && similarScenario is not null)
                AddHistorical(results, ForecastBasis.Scenario, similarScenario, frame, usable.Value);
        }
        if (total.Charge == ChargeState.Charging && total.FullWh is double capacity && total.RemainingWh is double energy &&
            capacity >= energy && total.PowerW is > .5 and double chargingW)
        {
            // Reserve a slower band for the final 20 percent. The current rate already reflects taper in this band.
            var taper = total.Percent is < 80 ? Math.Max(0, capacity - Math.Max(energy, capacity * .8)) : 0;
            var typicalWork = capacity - energy + .55 * taper;
            var rolling = Recent(ForecastBasis.Charging, frame.CapturedAt, 5, typicalWork, measurements, gapSeconds, charging: true);
            charging = rolling ?? Estimate(ForecastBasis.Charging, typicalWork, chargingW, chargingW * .55, chargingW * 1.3, 0, 1);
        }
        return new(reserve, [.. results], charging, scenario);
    }

    private static void AddHistorical(List<RuntimeEstimate> results, ForecastBasis basis, IEnumerable<EnergySession> sessions,
        BatterySnapshot frame, double usable)
    {
        var rates = sessions.Where(item => Comparable(item) && SameBattery(item, frame))
            .Select(item => item.DischargedWh * 3600 / item.CoveredSeconds).Where(value => value > .5).Order().ToArray();
        if (rates.Length >= 3)
            results.Add(Estimate(basis, usable, Quantile(rates, .5), Quantile(rates, .15), Quantile(rates, .85), 65, rates.Length));
    }

    private static RuntimeEstimate? Recent(ForecastBasis basis, DateTimeOffset at, int minutes, double energy,
        IReadOnlyList<PowerReading> source, int gapSeconds, bool charging)
    {
        var start = at.AddMinutes(-minutes);
        var seconds = 0d;
        var weighted = 0d;
        var values = new List<double>();
        for (var index = 1; index < source.Count; index++)
        {
            var previous = source[index - 1];
            var current = source[index];
            if (current.At <= start || current.At > at || (current.At - previous.At).TotalSeconds > gapSeconds)
                continue;
            var elapsed = (current.At - (previous.At > start ? previous.At : start)).TotalSeconds;
            var left = charging ? previous.Watts : -previous.Watts;
            var right = charging ? current.Watts : -current.Watts;
            if (elapsed <= 0 || !double.IsFinite(left) || !double.IsFinite(right) || left <= .5 || right <= .5)
                continue;
            var rate = (left + right) / 2;
            seconds += elapsed;
            weighted += rate * elapsed;
            values.Add(rate);
        }
        var coverage = 100 * seconds / (minutes * 60);
        if (coverage < 35 || values.Count < 3)
            return null;
        values.Sort();
        return Estimate(basis, energy, weighted / seconds, Quantile(values, .15), Quantile(values, .85), coverage, values.Count);
    }

    private static RuntimeEstimate Estimate(ForecastBasis basis, double energy, double rate, double low, double high,
        double coverage, int count)
    {
        var typical = 3600 * energy / Math.Max(.5, rate);
        var minimum = 3600 * energy / Math.Max(rate, high);
        var maximum = 3600 * energy / Math.Max(.5, Math.Min(low, rate));
        var confidence = coverage >= 80 && count >= 12 && high <= low * 1.35 ? EstimateConfidence.High
            : coverage >= 60 && count >= 3 ? EstimateConfidence.Moderate : EstimateConfidence.Low;
        if (basis == ForecastBasis.Charging && confidence == EstimateConfidence.High)
            confidence = EstimateConfidence.Moderate;
        return new(basis, typical, minimum, maximum, rate, Math.Clamp(coverage, 0, 100), confidence, count);
    }

    private static double Quantile(IReadOnlyList<double> sorted, double fraction) =>
        sorted[(int)Math.Round((sorted.Count - 1) * fraction)];

    public static EnergyInsights Insights(PeriodStatistics stats, IReadOnlyList<SessionAnalysisData> sessions, ApplicationSummary[] apps)
    {
        var result = new List<EnergyInsight>();
        if (stats.StandbyWhPerHour is > 1 and double standby && stats.StandbySeconds >= 7200)
            result.Add(new(InsightKind.StandbyDrain, standby, null, stats.Incomplete));
        if (stats.FirstHealth - stats.LastHealth is > 3 and double health)
            result.Add(new(InsightKind.CapacityChange, health, stats.LastHealth, 2));
        if (stats.PeakDischargeW is double peak && stats.AverageDischargeW is double average && peak > Math.Max(20, average * 2))
        {
            var spikes = sessions.Count(item => item.PeakPowerW >= Math.Max(20, average * 2));
            if (spikes >= 3)
                result.Add(new(InsightKind.FrequentSpikes, peak, average, spikes));
        }
        var cohort = sessions.Where(item => item.CoveragePercent >= 65 && item.DurationSeconds >= 600 &&
            item.AveragePowerW < -.5 && item.DesignWh > 0 && item.BatteryIds.Length > 0)
            .GroupBy(item => string.Join("/", item.BatteryIds.Order(StringComparer.Ordinal)), StringComparer.Ordinal)
            .OrderByDescending(group => group.Count()).FirstOrDefault()?.ToArray() ?? [];
        if (cohort.Length >= 3)
        {
            var design = cohort[0].DesignWh!.Value;
            cohort = cohort.Where(item => Math.Abs(item.DesignWh.GetValueOrDefault() - design) / design <= .10).ToArray();
        }
        var valid = cohort.Select(item => -item.AveragePowerW!.Value).Order().ToArray();
        if (valid.Length >= 4 && valid[^1] > valid[valid.Length / 2] * 1.5)
            result.Add(new(InsightKind.HighDrain, valid[^1], valid[valid.Length / 2], valid.Length));
        if (valid.Length >= 4 && valid[^1] - valid[0] > 4)
            result.Add(new(InsightKind.SessionDifference, valid[0], valid[^1], valid.Length));
        Associate(InsightKind.BrightnessAssociation, cohort.Where(item => item.Brightness?.Mean <= 40),
            cohort.Where(item => item.Brightness?.Mean >= 70), "≤ 40%", "≥ 70%");
        Associate(InsightKind.RefreshAssociation, cohort.Where(item => item.Refresh?.Mean <= 65),
            cohort.Where(item => item.Refresh?.Mean >= 100), "≤ 65 Hz", "≥ 100 Hz");
        var profiles = cohort.Where(item => !string.IsNullOrEmpty(item.PowerProfile)).GroupBy(item => item.PowerProfile, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count()).Take(2).ToArray();
        if (profiles.Length == 2)
            Associate(InsightKind.ProfileAssociation, profiles[0], profiles[1], profiles[0].Key, profiles[1].Key);
        foreach (var app in apps.Where(item => item.RunningSeconds >= 120 && (item.MeanCpu >= 10 || item.MeanGpu >= 15)).Take(4))
            result.Add(new(app.ForegroundSeconds < app.RunningSeconds * .1 ? InsightKind.BackgroundActivity : InsightKind.BusyApplications,
                app.MeanCpu, app.MeanGpu, app.ProcessCount, app.Executable));
        return new([.. result], valid.Length);

        void Associate(InsightKind kind, IEnumerable<SessionAnalysisData> first, IEnumerable<SessionAnalysisData> second,
            string? firstLabel, string? secondLabel)
        {
            var a = first.Select(item => -item.AveragePowerW!.Value).ToArray();
            var b = second.Select(item => -item.AveragePowerW!.Value).ToArray();
            if (a.Length >= 3 && b.Length >= 3 && Math.Abs(a.Average() - b.Average()) >= 1)
                result.Add(new(kind, a.Average(), b.Average(), a.Length + b.Length, firstLabel, secondLabel));
        }
    }
}
