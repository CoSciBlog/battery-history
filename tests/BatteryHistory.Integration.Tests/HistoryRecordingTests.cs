using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Persistence;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Integration.Tests;

public sealed class HistoryRecordingTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("BatteryHistory-recording-");

    [Fact]
    public void UpgradesTheSetupSchemaAndStoresOneAtomicBatch()
    {
        var database = new SqliteDatabase(Path.Combine(_root.FullName, "history.sqlite"));
        using (var connection = database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE schema_history(version INTEGER PRIMARY KEY, applied_utc TEXT NOT NULL);
                INSERT INTO schema_history VALUES(1, 'seed');
                PRAGMA user_version=1;
                """;
            command.ExecuteNonQuery();
        }

        var history = new SqliteHistoryStore(database);
        history.Initialize();
        history.Initialize();
        var engine = new SessionEngine(new RecordingOptions());
        var first = Sample(0);
        var second = Sample(5);
        var batch = new[] { engine.Record(first), engine.Record(second) };
        history.WriteBatch(batch, second.Utc);
        var rows = history.ReadBatteryHistory(first.Utc, second.Utc.AddSeconds(1), 10);

        Assert.Equal(2, rows.Length);
        Assert.Equal(second.Utc, rows[0].CapturedAt);
        Assert.Null(Assert.Single(rows[0].Batteries).TemperatureC);
        Assert.Equal(-10, Assert.Single(rows[0].Batteries).PowerW);
        Assert.Single(history.ReadBatteryHistory(first.Utc, second.Utc, 1));
        Assert.Equal(batch[^1].Checkpoint.Current!.Id, history.ReadCheckpoint()!.Current!.Id);
        Assert.Single(history.ReadSessions(first.Utc, second.Utc.AddSeconds(1), 10));
        Assert.Single(history.ReadSystemSessions(first.Utc, second.Utc.AddSeconds(1), 10));
        Assert.Equal(new HistoryStatus(SqliteDatabase.CurrentSchemaVersion, second.Utc, 2), history.GetStatus());

        using var verification = database.Open(readOnly: true);
        using var query = verification.CreateCommand();
        query.CommandText = "SELECT applied_utc FROM schema_history WHERE version=1;";
        Assert.Equal("seed", query.ExecuteScalar());
        query.CommandText = "SELECT count(*) FROM battery_health;";
        Assert.Equal(1L, query.ExecuteScalar());
    }

    [Fact]
    public void RollsBackAnInvalidBatchAndRoundTripsBackupWithoutOverwriting()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "history.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var sample = Sample(0);
        var bad = sample with { Snapshot = sample.Snapshot with
            { Batteries = [sample.Snapshot.Batteries[0], sample.Snapshot.Batteries[0]] } };
        var wrong = new SessionEngine(new RecordingOptions()).Record(bad);
        Assert.Throws<SqliteException>(() => history.WriteBatch([wrong], sample.Utc));
        Assert.Equal(0, history.GetStatus().Samples);
        Assert.Null(history.ReadCheckpoint());

        history.WriteBatch([new SessionEngine(new RecordingOptions()).Record(sample)], sample.Utc);
        var backup = Path.Combine(_root.FullName, "backup.sqlite");
        var restored = Path.Combine(_root.FullName, "restored.sqlite");
        db.BackupTo(backup);
        Assert.Throws<IOException>(() => db.BackupTo(backup));
        SqliteDatabase.RestoreToNewDatabase(backup, restored);
        Assert.Equal(["ok"], new SqliteDatabase(restored).CheckIntegrity());
        Assert.Equal(1, new SqliteHistoryStore(new SqliteDatabase(restored)).GetStatus().Samples);
    }

    [Fact]
    public void DesktopSeriesKeepPacksSeparateAndBreakAtRecordingGaps()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "series.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var first = Sample(0);
        var original = Assert.Single(first.Snapshot.Batteries);
        var secondPack = original with { Id = "other", FullWh = 10, RemainingWh = 8, Percent = 80, PowerW = -2 };
        var both = new[] { original, secondPack };
        first = first with { Snapshot = first.Snapshot with { Batteries = both, Total = BatteryMath.Aggregate(both, null, false) } };
        var paused = Sample(5) with { Event = PowerEvent.RecordingPaused, IncludeSample = false };
        var resumed = Sample(120) with { Event = PowerEvent.RecordingResumed };
        var engine = new SessionEngine(new RecordingOptions());
        history.WriteBatch([engine.Record(first), engine.Record(paused), engine.Record(resumed)], resumed.Utc);

        var end = resumed.Utc.AddSeconds(1);
        var catalog = history.ReadCatalog();
        Assert.Equal(first.Utc, catalog.FirstSample);
        Assert.Equal(resumed.Utc, catalog.LastSample);
        Assert.Equal(2, catalog.Batteries.Length);
        var token = TestContext.Current.CancellationToken;
        var selected = history.ReadSeries(first.Utc, end, HistoryMetric.Percent, "other", 100, token);
        Assert.Equal(80, Assert.Single(selected.Points).Mean);
        var total = history.ReadSeries(first.Utc, end, HistoryMetric.Percent, null, 100, token);
        Assert.Equal(2, total.Points.Length);
        Assert.True(total.Points[^1].BreakBefore);
        Assert.Contains(total.Markers, marker => marker is { Kind: "Gap", End: not null } && marker.At == paused.Utc);
        Assert.Empty(history.ReadSeries(first.Utc, end, HistoryMetric.TemperatureC, "test", 100, token).Points);
        Assert.Equal(-10d / 15d, history.ReadSeries(first.Utc, end, HistoryMetric.CurrentA, "test", 1, token).Points[0].Mean, 10);
        Assert.Equal(2, history.GetStatus().Samples);
    }

    [Fact]
    public void EstimatedRuntimeUsesBatteryReadingsAndBreaksAcrossAcPower()
    {
        var history = new SqliteHistoryStore(new SqliteDatabase(Path.Combine(_root.FullName, "runtime.sqlite")));
        history.Initialize();
        var first = Sample(0);
        var ac = Sample(5);
        ac = ac with { Snapshot = ac.Snapshot with { Power = PowerSource.External, SystemRemainingSeconds = 10800 } };
        var fallback = Sample(10);
        fallback = fallback with { Snapshot = fallback.Snapshot with
        {
            Total = fallback.Snapshot.Total with { PowerW = null },
            Batteries = [fallback.Snapshot.Batteries[0] with { PowerW = null, DriverRemainingSeconds = 5400 }],
            SystemRemainingSeconds = 7200
        } };
        var engine = new SessionEngine(new RecordingOptions());
        history.WriteBatch([engine.Record(first), engine.Record(ac), engine.Record(fallback)], fallback.Utc);
        var token = TestContext.Current.CancellationToken;
        var end = fallback.Utc.AddSeconds(1);
        var total = history.ReadSeries(first.Utc, end, HistoryMetric.EstimatedRuntimeHours, null, 50, token).Points;
        Assert.Equal([2.5, 2], total.Select(point => point.Mean));
        Assert.True(total[1].BreakBefore);
        var pack = history.ReadSeries(first.Utc, end, HistoryMetric.EstimatedRuntimeHours, "test", 50, token).Points;
        Assert.Equal([2.5, 1.5], pack.Select(point => point.Mean));
        Assert.True(pack[1].BreakBefore);
        Assert.Empty(history.ReadSeries(ac.Utc, fallback.Utc, HistoryMetric.EstimatedRuntimeHours, null, 50, token).Points);
    }

    [Fact]
    public void ChargingEstimatesAndMainsPeriodsUseRecordedSamples()
    {
        var history = new SqliteHistoryStore(new SqliteDatabase(Path.Combine(_root.FullName, "charging.sqlite")));
        history.Initialize();
        var start = Sample(0);
        var charging = OnMains(5, 25, 20, ChargeState.Charging);
        var stillCharging = OnMains(10, 30, 20, ChargeState.Charging);
        var full = OnMains(15, 50, 0, ChargeState.Idle);
        var stillFull = OnMains(20, 50, 0, ChargeState.Idle);
        var engine = new SessionEngine(new RecordingOptions { ChargeConfirmations = 1 });
        history.WriteBatch(new[] { start, charging, stillCharging, full, stillFull }.Select(engine.Record).ToArray(), stillFull.Utc);
        var token = TestContext.Current.CancellationToken;
        var end = stillFull.Utc.AddMinutes(2);

        var estimates = history.ReadSeries(start.Utc, end, HistoryMetric.EstimatedChargingHours, null, 128, token);
        Assert.Equal([1.25, 1], estimates.Points.Select(point => point.Mean));
        Assert.Equal([1.25, 1], history.ReadSeries(start.Utc, end, HistoryMetric.EstimatedChargingHours, "test", 128, token)
            .Points.Select(point => point.Mean));
        Assert.Empty(history.ReadSeries(full.Utc, end, HistoryMetric.EstimatedChargingHours, null, 128, token).Points);
        Assert.Contains(estimates.Markers, marker => marker.Kind == "ChargingPhase" && marker.At == charging.Utc && marker.End == full.Utc);
        Assert.Contains(estimates.Markers, marker => marker.Kind == "MainsPhase" && marker.At == full.Utc && marker.End == stillFull.Utc);
        Assert.Equal(100, history.ReadSeries(start.Utc, end, HistoryMetric.Percent, null, 128, token).Points[^1].Mean);
        Assert.Equal(0, history.ReadSeries(start.Utc, end, HistoryMetric.PowerW, null, 128, token).Points[^1].Mean);

        history.CompactTelemetry(start.Utc.AddDays(8), new(1, 2, 3, 4), 20, token);
        Assert.Empty(history.ReadBatteryHistory(start.Utc, end, 10));
        var compacted = Assert.Single(history.ReadSeries(start.Utc, end, HistoryMetric.EstimatedChargingHours, null, 128, token).Points);
        Assert.Equal(2, compacted.Count);
        Assert.Equal(1, compacted.Minimum);
        Assert.Equal(1.25, compacted.Maximum);
        Assert.Equal(5, compacted.CoveredSeconds);
        Assert.Equal(1.25, compacted.Mean);

        Observation OnMains(int offset, double remaining, double watts, ChargeState state)
        {
            var sample = Sample(offset);
            var battery = sample.Snapshot.Batteries[0] with { RemainingWh = remaining, PowerW = watts, Charge = state };
            return sample with { Snapshot = sample.Snapshot with
                { Power = PowerSource.External, Batteries = [battery], Total = BatteryMath.Aggregate([battery], null, false) } };
        }
    }

    [Fact]
    public void SessionNotesRoundTripAndRespectPagingFilters()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "annotations.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var first = Sample(0);
        var second = Sample(8) with { Event = PowerEvent.Manual };
        var third = Sample(16) with { Event = PowerEvent.Manual };
        var end = third.Utc.AddSeconds(1);
        var engine = new SessionEngine(new RecordingOptions());
        var start = engine.Record(first);
        history.WriteBatch([start, engine.Record(second), engine.Record(third)], third.Utc);
        var id = start.Checkpoint.Current!.Id;
        var note = new SessionAnnotation(" Playback ", "test, vidéo");
        Assert.False(history.SaveAnnotation(Guid.NewGuid(), note));
        Assert.True(history.SaveAnnotation(id, note));
        Assert.Equal(note with { Note = "Playback" }, history.FindSession(id)!.Annotation);
        var filter = new SessionFilter(SessionKind.Discharging, SessionOrder.Oldest, BatteryId: "test");
        var token = TestContext.Current.CancellationToken;
        var page = history.FindSessions(first.Utc, end, filter, 1, token);
        Assert.True(page.HasNext);
        Assert.Equal(id, Assert.Single(page.Items).Session.Id);
        Assert.NotEqual(id, Assert.Single(history.FindSessions(first.Utc, end, filter with { Page = 1 }, 1, token).Items).Session.Id);
        Assert.Single(history.FindSessions(first.Utc, end, filter with { Search = "PLAYBACK", MinimumWatts = 9 }, 10, token).Items);
        Assert.Empty(history.FindSessions(first.Utc, end, filter with { BatteryId = "absent" }, 10, token).Items);
        Assert.Empty(history.FindSessions(first.Utc, end, filter with { Kind = SessionKind.Charging }, 10, token).Items);
        Assert.Equal(["ok"], db.CheckIntegrity());
    }

    [Fact]
    public void FiltersRecordedOperatingPhasesAfterARefinedSleepNotification()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "phases.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var engine = new SessionEngine(new RecordingOptions());
        Observation At(int seconds, PowerSource power, ChargeState charge, MachinePowerState state = MachinePowerState.Awake,
            PowerEvent signal = PowerEvent.None)
        {
            var sample = Sample(seconds);
            return sample with
            {
                Machine = sample.Machine with { State = state }, Event = signal,
                Snapshot = sample.Snapshot with { Power = power, Total = sample.Snapshot.Total with { Charge = charge } }
            };
        }

        var battery = Sample(0);
        var mains = At(5, PowerSource.External, ChargeState.Idle);
        var charging = At(10, PowerSource.External, ChargeState.Charging);
        var confirmed = At(15, PowerSource.External, ChargeState.Charging);
        var asleep = At(20, PowerSource.External, ChargeState.Charging, MachinePowerState.Sleeping, PowerEvent.Suspend);
        var hibernate = At(21, PowerSource.External, ChargeState.Charging, MachinePowerState.Hibernate, PowerEvent.Hibernate);
        var resume = At(90, PowerSource.Battery, ChargeState.Discharging, signal: PowerEvent.Resume);
        history.WriteBatch(new[] { battery, mains, charging, confirmed, asleep, hibernate, resume }
            .Select(engine.Record).ToArray(), resume.Utc);
        var token = TestContext.Current.CancellationToken;
        SessionDetails[] Filter(SessionKind kind) => history.FindSessions(battery.Utc, resume.Utc.AddSeconds(1), new(kind), 20, token).Items;
        Assert.Equal(2, Filter(SessionKind.OnBattery).Length);
        Assert.Equal(SessionPhase.OnMains, Assert.Single(Filter(SessionKind.OnMains)).Session.GetPhase());
        Assert.Equal(SessionPhase.Charging, Assert.Single(Filter(SessionKind.ActiveCharging)).Session.GetPhase());
        Assert.Equal(asleep.Utc, Assert.Single(Filter(SessionKind.Hibernate)).Session.StartedAt);
        Assert.Empty(Filter(SessionKind.Sleep));
    }

    [Theory]
    [InlineData(false, 240)]
    [InlineData(true, 240)]
    [InlineData(true, 0)]
    public void PersistsShutdownChangeAcrossRestartAndUpgrade(bool legacy, int startupSeconds)
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "shutdown.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var engine = new SessionEngine(new RecordingOptions());
        var first = Sample(0);
        var stop = Sample(4) with { Machine = first.Machine with { State = MachinePowerState.Off },
            Event = PowerEvent.Shutdown, IncludeSample = false };
        history.WriteBatch([engine.Record(first), engine.Record(stop)], stop.Utc);
        var boot = Sample(478140);
        BatteryReading[] packs = [boot.Snapshot.Batteries[0] with { Percent = 58, RemainingWh = 29 }];
        boot = boot with
        {
            Snapshot = boot.Snapshot with { Batteries = packs, Total = BatteryMath.Aggregate(packs, null, false) },
            Machine = boot.Machine with { BootId = "new", BootAt = boot.Utc.AddSeconds(-startupSeconds) }
        };
        var restart = new SessionEngine(new RecordingOptions(), history.ReadCheckpoint()).Record(boot);
        var off = Assert.Single(restart.Sessions, item => item.Machine == MachinePowerState.Off);
        if (legacy)
        {
            var empty = off with { BatteryIds = [], Presence = BatteryPresence.Unknown, StartWh = null, EndWh = null,
                StartPercent = null, EndPercent = null, ChargedWh = 0 };
            restart = restart with { Sessions = restart.Sessions.Select(item => item == off ? empty : item).ToArray() };
        }
        history.WriteBatch([restart], boot.Utc);
        if (legacy)
        {
            using var connection = db.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM schema_history WHERE version=11; PRAGMA user_version=10;";
            command.ExecuteNonQuery();
        }
        history.Initialize();
        history.Initialize();
        var token = TestContext.Current.CancellationToken;
        var until = boot.Utc.AddSeconds(1);
        var page = history.FindSessions(first.Utc, until, new(SessionKind.Off, BatteryId: "test"), 10, token);
        Assert.Equal(8, Assert.Single(page.Items).Session.PercentChange);
        Assert.Equal(4, history.FindSession(off.Id)!.Session.ChargedWh);
        Assert.Equal(2, history.GetStatus().Samples);
        var export = history.ReadExport(new(CollectorProtocol.Version, SessionId: off.Id), until, token).ToArray();
        Assert.Equal(8, Assert.Single(export, row => row.Metric == "NetPercentagePoints").Value);
        Assert.Equal(4, Assert.Single(export, row => row.Metric == "NetWh").Value);
        Assert.All(export, row => Assert.Equal(0, row.CoveredSeconds));
        Assert.Equal(["ok"], db.CheckIntegrity());
    }

    [Fact]
    public void ExportsAllReadingsAndLimitsRangeAndSession()
    {
        var db = new SqliteDatabase(Path.Combine(_root.FullName, "export.sqlite"));
        var history = new SqliteHistoryStore(db);
        history.Initialize();
        var engine = new SessionEngine(new RecordingOptions());
        var first = Sample(0);
        var next = Sample(8) with { Event = PowerEvent.Manual };
        var start = engine.Record(first);
        var batch = new[] { start, engine.Record(next) }.Concat(Enumerable.Range(2, 140)
            .Select(index => engine.Record(Sample(index * 8)))).ToArray();
        var now = batch[^1].Observation.Utc;
        history.WriteBatch(batch, now);
        var token = TestContext.Current.CancellationToken;
        const int version = CollectorProtocol.Version;

        HistoryExportRow[] Percent(HistoryExportRequest request) => history.ReadExport(request, now, token)
            .Where(row => row.Metric == nameof(HistoryMetric.Percent) && row.BatteryId == "test").ToArray();

        var all = Percent(new(version));
        Assert.Equal(batch.Length, all.Length);
        Assert.Equal(now, all[^1].Timestamp);
        Assert.Equal(next.Utc, Assert.Single(Percent(new(version, first.Utc.AddSeconds(1), next.Utc.AddSeconds(1)))).Timestamp);
        Assert.Equal([first.Utc, next.Utc], Percent(new(version, SessionId: start.Checkpoint.Current!.Id)).Select(row => row.Timestamp));
        Assert.Empty(Percent(new(version, now.AddSeconds(1), now.AddSeconds(2))));
        Assert.Throws<KeyNotFoundException>(() => Percent(new(version, SessionId: Guid.NewGuid())));
    }

    [Fact]
    public async Task FramingRoundTripsRequestsAndRejectsOversizeBeforeAllocation()
    {
        var request = new CollectorRequest(CollectorProtocol.Version, CollectorOperation.History, Sample(0).Utc, Sample(5).Utc, 7);
        await using var memory = new MemoryStream();
        await CollectorProtocol.WriteAsync(memory, request, TestContext.Current.CancellationToken);
        memory.Position = 0;
        var copy = await CollectorProtocol.ReadAsync<CollectorRequest>(memory, TestContext.Current.CancellationToken);
        Assert.Equal(request, copy);

        var header = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(header, CollectorProtocol.MaximumMessageBytes + 1);
        await using var oversized = new MemoryStream(header);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CollectorProtocol.ReadAsync<CollectorRequest>(oversized, TestContext.Current.CancellationToken).AsTask());
    }

    public void Dispose() => _root.Delete(recursive: true);

    private static Observation Sample(int offset)
    {
        var utc = DateTimeOffset.UnixEpoch.AddDays(1).AddSeconds(offset);
        BatteryReading[] packs =
        [
            new("test", BatterySource.WindowsBattery, DataQuality.Measured | DataQuality.Partial,
                "Fake", "Test fixture", null, false, 50, 25, 50, 55, -10, 15, null, null, ChargeState.Discharging)
        ];
        return new(new(utc, PowerSource.Battery, BatteryPresence.Present, BatterySource.WindowsBattery,
                packs, BatteryMath.Aggregate(packs, null, false), 0),
            new("test-boot", utc.AddSeconds(-offset-5), 5000 + offset * 1000, MachinePowerState.Awake),
            CaptureHealth: offset == 0);
    }
}
