using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Persistence;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Integration.Tests;

public sealed class RetentionTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("BatteryHistory-retention-");

    [Fact]
    public void PromotesRawBatteryHardwareAndApplicationDataWithoutLosingCountsOrDuplicating()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "retention.sqlite"));
        var store = new SqliteHistoryStore(db);
        store.Initialize();
        var now = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
        var start = now.AddDays(-8);
        var token = TestContext.Current.CancellationToken;
        var engine = new SessionEngine(new RecordingOptions());
        var pack = new BatteryReading("pack", BatterySource.WindowsBattery, DataQuality.Measured, null, null, null, false,
            60, 30, 50, 50, -10, 15, 50, null, ChargeState.Discharging);
        Observation Sample(int offset)
        {
            var time = start.AddSeconds(offset);
            return new(new(time, PowerSource.Battery, BatteryPresence.Present, BatterySource.WindowsBattery, [pack],
                BatteryMath.Aggregate([pack], null, false), 0), new("boot", start, offset * 1000, MachinePowerState.Awake),
                CaptureHealth: offset == 5);
        }
        store.WriteBatch([engine.Record(Sample(5)), engine.Record(Sample(10)), engine.Record(Sample(15))], start.AddSeconds(15));
        store.WriteHardware(new(HardwareProvider.Cpu, start.AddSeconds(5), ProviderAvailability.Available,
            [new(HardwareMetric.CpuUsage, "", 10)]), 5);
        store.WriteHardware(new(HardwareProvider.Cpu, start.AddSeconds(15), ProviderAvailability.Available,
            [new(HardwareMetric.CpuUsage, "", 40)]), 10);
        store.WriteProcesses("operator", "boot", 1, start.AddSeconds(5), [new(4, start, "alpha.exe", 5, 2, 10, null, 100, null, 8, 3)]);
        store.WriteProcesses("operator", "boot", 1, start.AddSeconds(15), [new(4, start, "alpha.exe", 10, 7, 40, null, 150, null, 12, 2)]);
        var filter = new RetentionPreference(1, 2, 3, 4);
        store.CompactTelemetry(now, filter, 20, token);
        store.CompactTelemetry(now, filter, 20, token);
        Assert.Empty(store.ReadBatteryHistory(start, now, 10));
        Assert.Single(store.ReadAnalysisSessions(start, now, 10, token));
        Assert.Equal(50, store.HealthSummary(start, now).Cycles);
        var charge = Assert.Single(store.ReadSeries(start, now, HistoryMetric.Percent, "pack", 4, token).Points);
        Assert.Equal(3, charge.Count);
        Assert.Equal(60, charge.Mean);
        Assert.Equal(10, charge.CoveredSeconds);
        var cpu = Assert.Single(store.ReadHardwareSeries(start, now, new(HardwareProvider.Cpu, HardwareMetric.CpuUsage, ""),
            4, token).Points);
        Assert.Equal(30, cpu.Mean);
        Assert.Equal(2, cpu.Count);
        Assert.Equal(15, cpu.CoveredSeconds);
        var application = Assert.Single(store.ReadApplications("operator", start, now, new(), 10, token).Items);
        Assert.Equal(30, application.MeanCpu);
        Assert.Equal(9, application.ForegroundSeconds);
        Assert.Equal(150, application.MaximumRamMiB);
        Assert.NotEmpty(store.ReadApplication("operator", application.Id, start, now, token).Activity);
        store.DeleteApplications("operator", store.ReadPreferences() with { TrackApplications = false });
        Assert.Empty(store.ReadApplications("operator", start, now, new(), 10, token).Items);
        Assert.Equal(["ok"], db.CheckIntegrity());
    }

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void RollsBackTheNewHardwareBucketWhenRawDeletionFails()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "rollback.sqlite"));
        var store = new SqliteHistoryStore(db);
        store.Initialize();
        var capture = new DateTimeOffset(2026, 11, 1, 0, 0, 5, TimeSpan.Zero);
        store.WriteHardware(new(HardwareProvider.Cpu, capture, ProviderAvailability.Available,
            [new(HardwareMetric.CpuUsage, "", 25)]), 5);
        using (var connection = db.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TRIGGER reject_raw_delete BEFORE DELETE ON hardware_readings BEGIN
                    SELECT RAISE(ABORT, 'fixture');
                END;
                """;
            command.ExecuteNonQuery();
        }
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<SqliteException>(() => store.CompactTelemetry(capture.AddDays(40), new(), 20, token));
        using var check = db.Open(readOnly: true);
        using var counts = check.CreateCommand();
        counts.CommandText = "SELECT (SELECT count(*) FROM hardware_readings)*10 + (SELECT count(*) FROM hardware_rollups);";
        Assert.Equal(10L, counts.ExecuteScalar());
    }
}
