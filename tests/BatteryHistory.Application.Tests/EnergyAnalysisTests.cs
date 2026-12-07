using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Application.Tests;

public sealed class EnergyAnalysisTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ForecastUsesCapacityAboveReserveAndRequiresCoveredSignedIntervals()
    {
        BatteryReading[] packs =
        [
            new("pack", BatterySource.WindowsBattery, DataQuality.Measured, null, null, null, false,
                50, 25, 50, 50, -10, 15, null, null, ChargeState.Discharging)
        ];
        var snapshot = new BatterySnapshot(Now, PowerSource.Battery, BatteryPresence.Present, BatterySource.WindowsBattery, packs,
            BatteryMath.Aggregate(packs, null, false), 0);
        var readings = Enumerable.Range(0, 13).Select(index => new PowerReading(Now.AddSeconds(index * 5 - 60), -10)).ToArray();
        var report = EnergyAnalysis.Forecast(snapshot, null, 10, readings, [], 20);
        Assert.Equal(7200, report.Estimates[0].TypicalSeconds);
        var recent = Assert.Single(report.Estimates, estimate => estimate.Basis == ForecastBasis.Minute1);
        Assert.Equal(100, recent.CoveragePercent);
        Assert.Equal(EstimateConfidence.High, recent.Confidence);
        Assert.DoesNotContain(report.Estimates, estimate => estimate.Basis == ForecastBasis.Minutes5);
        var missing = readings.Select(reading => reading with { Watts = double.NaN }).ToArray();
        Assert.Single(EnergyAnalysis.Forecast(snapshot, null, 10, missing, [], 20).Estimates);
        var below = snapshot with { Total = snapshot.Total with { RemainingWh = 3 } };
        Assert.All(EnergyAnalysis.Forecast(below, null, 10, readings, [], 20).Estimates, item =>
            Assert.Equal(0, item.TypicalSeconds));
    }

    [Fact]
    public void ChargingEstimateAccountsForTheFinalBand()
    {
        var before = new BatteryTotal(50, 25, 50, 50, 10, DataQuality.Measured, ChargeState.Charging);
        var snapshot = new BatterySnapshot(Now, PowerSource.External, BatteryPresence.Present, BatterySource.WindowsBattery,
            [], before, 0);
        var estimate = EnergyAnalysis.Forecast(snapshot, null, 10, [], [], 20).Charging;
        Assert.NotNull(estimate);
        Assert.True(estimate.TypicalSeconds > 25d / 10 * 3600);
        Assert.InRange(estimate.TypicalSeconds, estimate.MinimumSeconds, estimate.MaximumSeconds);
    }

    [Fact]
    public void ReportsCoverageAndOmitsEnergyFromPartiallySelectedSessions()
    {
        var complete = Session(Now.AddHours(-2), Now.AddHours(-1));
        var acrossBoundary = Session(Now.AddHours(-4), Now.AddHours(-2.5));
        var stats = EnergyAnalysis.Statistics([complete, acrossBoundary], Now.AddHours(-3), Now);
        Assert.Equal(10, stats.DischargedWh);
        Assert.Equal(10, stats.AverageDischargeW);
        Assert.Equal(1, stats.Incomplete);
        Assert.Equal(1, stats.Comparable);
        Assert.True(stats.ActiveSeconds > 3600);
    }

    [Fact]
    public void RequiresRepeatedComparableObservationsBeforeReportingDisplayAssociations()
    {
        var candidates = Enumerable.Range(0, 6).Select(index =>
        {
            var low = index < 3;
            return new SessionAnalysisData(Guid.NewGuid(), Now.AddDays(-index), Now, 1800, 80, 40, 50, 5,
                low ? -8 : -12, 14, 95, ["pack"], null, null, null, null, null,
                new(low ? 30 : 80, 85, 1800, 100), new(low ? 60 : 120, 120, 1800, 100),
                low ? "Balanced" : "Performance", true, null, null, 95, [], []);
        }).ToArray();
        var stats = EnergyAnalysis.Statistics([], Now.AddDays(-8), Now);
        Assert.Contains(EnergyAnalysis.Insights(stats, candidates, []).Items, item =>
            item.Kind == InsightKind.RefreshAssociation && item.Observations == 6);
        Assert.DoesNotContain(EnergyAnalysis.Insights(stats, candidates.Take(5).ToArray(), []).Items,
            item => item.Kind is InsightKind.RefreshAssociation or InsightKind.BrightnessAssociation);
    }

    private static EnergySession Session(DateTimeOffset start, DateTimeOffset end) =>
        new(Guid.NewGuid(), Guid.NewGuid(), start, end, MachinePowerState.Awake, PowerSource.Battery, BatteryPresence.Present,
            ChargeState.Discharging, ["pack"], SessionReason.Started, SessionReason.Manual, 80, 60, 40, 30, 50)
        {
            ActiveSeconds = (end - start).TotalSeconds, ElapsedSeconds = (end - start).TotalSeconds,
            CoveredSeconds = 3600, DischargedWh = 10, Quality = DataQuality.Calculated, PeakDischargeW = 15,
            EstimatedFullRuntimeSeconds = 18000
        };
}
