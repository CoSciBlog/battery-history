using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BatteryHistory.Collector;

internal sealed partial class EnergyQueries(IEnergyAnalysisStore analysis, IHistoryStore battery, IDesktopHistory sessions,
    IHardwareHistory hardware, IApplicationHistory apps, CollectorRuntime runtime, HardwareCollector collector,
    RecordingOptions options, TimeProvider clock, ILogger<EnergyQueries> logger) : BackgroundService
{
    public PeriodStatistics Statistics(DateTimeOffset from, DateTimeOffset until, CancellationToken token)
    {
        var readings = analysis.ReadAnalysisSessions(from, until, 8192, token);
        var stats = EnergyAnalysis.Statistics(readings, from, until);
        var health = analysis.HealthSummary(from, until);
        return stats with { FirstHealth = health.First, LastHealth = health.Last, FirmwareCycles = health.Cycles,
            Incomplete = stats.Incomplete + (readings.Length == 8192 ? 1 : 0) };
    }

    public ForecastReport Forecast(CancellationToken token)
    {
        var frame = runtime.Live?.Snapshot;
        var settings = collector.Preferences;
        if (frame is null)
            return new(settings.ReservePercent, [], null);
        var now = frame.CapturedAt;
        var history = analysis.ReadAnalysisSessions(now.AddDays(-60), now, 128, token).Where(EnergyAnalysis.Comparable).ToArray();
        var readings = analysis.ReadPowerReadings(now.AddMinutes(-60).AddSeconds(-options.MaximumGapSeconds), now, token);
        var current = battery.ReadCheckpoint()?.Current;
        string? scenario = null;
        var matches = new List<EnergySession>();
        if (settings.TrackApplications && frame.Power == PowerSource.Battery)
        {
            var foreground = apps.ReadApplications(collector.OperatorKey, now.AddMinutes(-5), now.AddSeconds(1),
                new(), 3, token).Items.FirstOrDefault(item => item.ForegroundSeconds >= 30);
            if (foreground is not null)
            {
                scenario = foreground.CustomCategory ?? foreground.Category.ToString();
                foreach (var comparable in history.Where(item => EnergyAnalysis.SameBattery(item, frame)).Take(12))
                {
                    token.ThrowIfCancellationRequested();
                    var prior = apps.ReadApplications(collector.OperatorKey, comparable.StartedAt,
                        comparable.EndedAt!.Value, new(), 1, token).Items.FirstOrDefault();
                    if (prior is not null && prior.Category == foreground.Category &&
                        string.Equals(prior.CustomCategory, foreground.CustomCategory, StringComparison.OrdinalIgnoreCase) &&
                        prior.ForegroundSeconds >= 60)
                        matches.Add(comparable);
                }
            }
        }
        return EnergyAnalysis.Forecast(frame, current, settings.ReservePercent, readings, history,
            options.MaximumGapSeconds, scenario, matches);
    }

    public SessionAnalysisData? Session(Guid id, CancellationToken token)
    {
        var details = sessions.FindSession(id);
        return details is null ? null : Describe(details.Session, details.Annotation?.Tags, true, token);
    }

    public EnergyInsights Insights(DateTimeOffset from, DateTimeOffset until, CancellationToken token)
    {
        var stats = Statistics(from, until, token);
        var cohort = analysis.ReadAnalysisSessions(from, until, 96, token).Where(EnergyAnalysis.Comparable).Take(20)
            .Select(session => Describe(session, null, false, token)).ToArray();
        var activity = apps.ReadApplications(collector.OperatorKey, from, until, new(Sort: ApplicationSort.Cpu), 15, token);
        return EnergyAnalysis.Insights(stats, cohort, activity.Items);
    }

    private SessionAnalysisData Describe(EnergySession session, string? tags, bool detailed, CancellationToken token)
    {
        var from = session.StartedAt;
        var end = session.EndedAt ?? clock.GetUtcNow();
        if (end <= from)
            end = from.AddMilliseconds(1);
        var at = from.AddMilliseconds((end - from).TotalMilliseconds / 2);
        var covered = session.CoveredSeconds > 0 || session.Quality.HasFlag(DataQuality.Reconstructed);
        var stats = new SessionAnalysisData(session.Id, from, session.EndedAt, session.ActiveSeconds, session.StartPercent,
            session.StartWh, session.DesignWh, covered ? session.DischargedWh : null, session.AverageW, session.PeakDischargeW,
            session.CoveragePercent, session.BatteryIds, tags,
            detailed ? Metric(HardwareProvider.Cpu, HardwareMetric.CpuUsage) : null,
            detailed ? Metric(HardwareProvider.Gpu, HardwareMetric.GpuUsage) : null,
            detailed ? Metric(HardwareProvider.Ram, HardwareMetric.RamUsed) : null,
            detailed ? Metric(HardwareProvider.Vram, HardwareMetric.VramUsed) : null,
            Metric(HardwareProvider.Display, HardwareMetric.DisplayBrightness),
            Metric(HardwareProvider.Display, HardwareMetric.DisplayRefresh),
            analysis.ReadHardwareSetting(HardwareProvider.Power, HardwareMetric.PowerScheme, at),
            detailed ? State(HardwareProvider.Wifi, HardwareMetric.Connected) : null,
            detailed ? State(HardwareProvider.Bluetooth, HardwareMetric.Enabled) : null,
            detailed ? State(HardwareProvider.Wwan, HardwareMetric.Connected) : null,
            detailed ? analysis.HealthSummary(from, end).Last : null,
            detailed ? apps.ReadApplications(collector.OperatorKey, from, end, new(), 16, token).Items : [],
            detailed ? hardware.ReadHardwareEvents(from, end, 48) : [],
            detailed ? apps.ReadApplicationEvents(collector.OperatorKey, from, end, 48, token) : []);
        return stats;

        bool? State(HardwareProvider provider, HardwareMetric metric) =>
            analysis.ReadHardwareSetting(provider, metric, at) switch { "0" => false, "1" => true, _ => null };

        MetricStatistics? Metric(HardwareProvider provider, HardwareMetric metric)
        {
            var points = hardware.ReadHardwareSeries(from, end, new(provider, metric, ""), 16, token).Points;
            if (points.Length == 0)
                return null;
            var seconds = points.Sum(item => item.CoveredSeconds);
            var mean = seconds > 0 ? points.Sum(item => item.Mean * item.CoveredSeconds) / seconds : points.Average(item => item.Mean);
            return new(mean, points.Max(item => item.Maximum), seconds,
                (int)Math.Min(int.MaxValue, points.Sum(item => (long)item.Count)));
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(3), clock, stoppingToken).ConfigureAwait(false);
            if (runtime.Live?.Machine.State is not MachinePowerState.Awake)
                continue;
            try
            {
                analysis.CompactTelemetry(clock.GetUtcNow(), collector.Preferences.Retention ?? new(),
                    options.MaximumGapSeconds, stoppingToken);
            }
            catch (Exception exception) when (exception is IOException or SqliteException or UnauthorizedAccessException)
            {
                MaintenanceError(logger, exception.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "History aggregation deferred ({Type})")]
    private static partial void MaintenanceError(ILogger logger, string type);
}
