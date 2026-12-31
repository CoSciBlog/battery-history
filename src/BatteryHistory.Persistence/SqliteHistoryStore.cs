using System.Globalization;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore(SqliteDatabase database) : IHistoryStore, IDesktopHistory, IHardwareHistory,
    IEnergyAnalysisStore, IReportArchive
{
    public void Initialize() => database.Initialize();

    public RecorderCheckpoint? ReadCheckpoint()
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, "SELECT checkpoint_json FROM recorder_state WHERE id=1;");
        return command.ExecuteScalar() is string json ? Deserialize<RecorderCheckpoint>(json) : null;
    }

    public void WriteBatch(IReadOnlyList<RecordedObservation> batch, DateTimeOffset heartbeat)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var item in batch)
        {
            var observation = item.Observation;
            var frame = observation.Snapshot;
            var utc = Milliseconds(observation.Utc);
            Execute(connection, transaction, "INSERT OR IGNORE INTO devices VALUES(1, $utc);", ("$utc", utc));
            foreach (var battery in frame.Batteries)
            {
                Execute(connection, transaction, """
                    INSERT INTO batteries VALUES($id, 1, $maker, $model, $chem, $utc, $utc)
                    ON CONFLICT(id) DO UPDATE SET last_seen_utc=max(batteries.last_seen_utc, excluded.last_seen_utc),
                        first_seen_utc=min(batteries.first_seen_utc, excluded.first_seen_utc),
                        manufacturer=coalesce(excluded.manufacturer, batteries.manufacturer),
                        model=coalesce(excluded.model, batteries.model), chemistry=coalesce(excluded.chemistry, batteries.chemistry);
                    """, ("$id", battery.Id), ("$maker", battery.Manufacturer), ("$model", battery.Model),
                    ("$chem", battery.Chemistry), ("$utc", utc));
            }

            if (observation.IncludeSample)
                InsertSample(connection, transaction, observation);

            foreach (var system in item.ClosedSystems)
                SaveSystem(connection, transaction, system);
            SaveSystem(connection, transaction, item.Checkpoint.System);
            foreach (var session in item.Sessions)
                SaveSession(connection, transaction, session);

            foreach (var gap in item.Gaps)
                Execute(connection, transaction, "INSERT INTO measurement_gaps VALUES(NULL, 1, $start, $end, $duration, $why);",
                    ("$start", Milliseconds(gap.StartedAt)), ("$end", Milliseconds(gap.EndedAt)),
                    ("$duration", gap.Seconds), ("$why", gap.Reason));

            if (observation.Event != PowerEvent.None)
                SaveEvent(connection, transaction, utc, observation.Event.ToString());
            if (item.ClockChanged)
                SaveEvent(connection, transaction, utc, "ClockChanged");
            if (item.Sessions.Any(session => session.BeginReason == SessionReason.BatteryChanged && session.StartedAt == observation.Utc))
                WriteHardwareEvent(connection, transaction, utc, (int)BatteryHistory.Contracts.HardwareProvider.Power,
                    BatteryHistory.Contracts.HardwareEventKind.BatteriesChanged, null, "", null, null);
            if (observation.IncludeSample && frame.Total.PowerW is < -20 and double power &&
                item.Checkpoint.Current is { CoveredSeconds: >= 120, AverageW: < 0 and double average } && -power >= -average * 2)
                WriteSpike(connection, transaction, utc, power);
        }

        Execute(connection, transaction, """
            INSERT INTO recorder_state VALUES(1, $checkpoint, $heartbeat)
            ON CONFLICT(id) DO UPDATE SET checkpoint_json=coalesce(excluded.checkpoint_json, recorder_state.checkpoint_json),
                heartbeat_utc=excluded.heartbeat_utc;
            """, ("$checkpoint", batch.Count > 0 ? Serialize(batch[^1].Checkpoint) : null),
            ("$heartbeat", Milliseconds(heartbeat)));
        transaction.Commit();
    }

    public BatterySnapshot[] ReadBatteryHistory(DateTimeOffset from, DateTimeOffset endExclusive, int limit)
    {
        ValidateRange(from, endExclusive, limit);
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, $"""
            WITH frames AS (
                SELECT * FROM samples WHERE utc >= $from AND utc < $endExclusive ORDER BY utc DESC, id DESC LIMIT $limit
            )
            SELECT {BatteryFrameColumns}
            FROM frames s LEFT JOIN battery_samples r ON r.sample_id=s.id
                LEFT JOIN batteries b ON b.id=r.battery_id
            ORDER BY s.utc DESC, s.id DESC, b.id;
            """, ("$from", Milliseconds(from)), ("$endExclusive", Milliseconds(endExclusive)), ("$limit", limit));
        using var reader = command.ExecuteReader();
        return [.. ReadBatteryFrames(reader, CancellationToken.None)];
    }

    private const string BatteryFrameColumns = """
        s.id, s.utc, s.power_source, s.presence, s.source, s.total_json,
        s.unavailable_interfaces, s.system_remaining_seconds,
        b.id, r.source, r.quality, b.manufacturer, b.model, b.chemistry, r.relative, r.percent,
        r.remaining_wh, r.full_wh, r.design_wh, r.power_w, r.voltage_v, r.cycles,
        r.temperature_c, r.charge, r.driver_seconds
        """;

    private static IEnumerable<BatterySnapshot> ReadBatteryFrames(SqliteDataReader reader, CancellationToken token)
    {
        var batteries = new List<BatteryReading>();
        long? id = null;
        BatterySnapshot? frame = null;
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if (id != reader.GetInt64(0))
            {
                if (frame is not null)
                    yield return frame with { Batteries = [.. batteries] };
                batteries.Clear();
                id = reader.GetInt64(0);
                frame = new(DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)), (PowerSource)reader.GetInt32(2),
                    (BatteryPresence)reader.GetInt32(3), (BatterySource)reader.GetInt32(4), [],
                    Deserialize<BatteryTotal>(reader.GetString(5)), reader.GetInt32(6), NullDouble(reader, 7));
            }

            if (!reader.IsDBNull(8))
            {
                batteries.Add(new(reader.GetString(8), (BatterySource)reader.GetInt32(9), (DataQuality)reader.GetInt32(10),
                    NullString(reader, 11), NullString(reader, 12), NullString(reader, 13), reader.GetBoolean(14),
                    NullDouble(reader, 15), NullDouble(reader, 16), NullDouble(reader, 17), NullDouble(reader, 18),
                    NullDouble(reader, 19), NullDouble(reader, 20), reader.IsDBNull(21) ? null : reader.GetInt32(21),
                    NullDouble(reader, 22), (ChargeState)reader.GetInt32(23), NullDouble(reader, 24)));
            }
        }

        if (frame is not null)
            yield return frame with { Batteries = [.. batteries] };
    }

    public EnergySession[] ReadSessions(DateTimeOffset from, DateTimeOffset endExclusive, int limit) =>
        ReadSessions<EnergySession>("energy_sessions", from, endExclusive, limit);

    public SystemSession[] ReadSystemSessions(DateTimeOffset from, DateTimeOffset endExclusive, int limit) =>
        ReadSessions<SystemSession>("system_sessions", from, endExclusive, limit);

    public HistoryStatus GetStatus()
    {
        using var connection = database.Open(readOnly: true);
        var count = database.UsesSampleTally ? "SELECT sample_count FROM sample_tally WHERE id=1" : "SELECT count(*) FROM samples";
        using var command = Command(connection, null, $"""
            SELECT (SELECT user_version FROM pragma_user_version),
              (SELECT heartbeat_utc FROM recorder_state WHERE id=1), ({count});
            """);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new(reader.GetInt32(0), reader.IsDBNull(1) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)),
            reader.GetInt64(2));
    }

    private T[] ReadSessions<T>(string table, DateTimeOffset from, DateTimeOffset endExclusive, int limit)
    {
        ValidateRange(from, endExclusive, limit);
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, $"""
            SELECT data_json FROM {table} WHERE min(start_utc, coalesce(end_utc, start_utc)) < $endExclusive
            AND (end_utc IS NULL OR max(start_utc, end_utc) >= $from)
            ORDER BY start_utc DESC, id LIMIT $limit;
            """, ("$from", Milliseconds(from)), ("$endExclusive", Milliseconds(endExclusive)), ("$limit", limit));
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
            result.Add(Deserialize<T>(reader.GetString(0)));
        return [.. result];
    }

    private static void InsertSample(SqliteConnection connection, SqliteTransaction transaction, Observation observation)
    {
        var frame = observation.Snapshot;
        var utc = Milliseconds(frame.CapturedAt);
        using var insert = Command(connection, transaction, """
            INSERT INTO samples VALUES(NULL, 1, $utc, $power, $presence, $source, $total, $unavailable, $seconds)
            RETURNING id;
            """, ("$utc", utc), ("$power", (int)frame.Power), ("$presence", (int)frame.Presence),
            ("$source", (int)frame.Source), ("$total", Serialize(frame.Total)), ("$unavailable", frame.UnavailableInterfaces),
            ("$seconds", frame.SystemRemainingSeconds));
        var sampleId = Convert.ToInt64(insert.ExecuteScalar(), CultureInfo.InvariantCulture);
        foreach (var battery in frame.Batteries)
        {
            Execute(connection, transaction, """
                INSERT INTO battery_samples VALUES($sample, $battery, $source, $quality, $relative, $percent,
                    $remaining, $full, $design, $rate, $voltage, $cycles, $temperature, $charge, $seconds);
                """, ("$sample", sampleId), ("$battery", battery.Id), ("$source", (int)battery.Source),
                ("$quality", (int)battery.Quality), ("$relative", battery.RelativeUnits), ("$percent", battery.Percent),
                ("$remaining", battery.RemainingWh), ("$full", battery.FullWh), ("$design", battery.DesignWh),
                ("$rate", battery.PowerW), ("$voltage", battery.VoltageV), ("$cycles", battery.CycleCount),
                ("$temperature", battery.TemperatureC), ("$charge", (int)battery.Charge), ("$seconds", battery.DriverRemainingSeconds));
            if (observation.CaptureHealth)
                Execute(connection, transaction, "INSERT INTO battery_health VALUES($battery, $sample, $utc, $full, $design, $cycles, $health, $source);",
                    ("$battery", battery.Id), ("$sample", sampleId), ("$utc", utc), ("$full", battery.FullWh),
                    ("$design", battery.DesignWh), ("$cycles", battery.CycleCount), ("$health", battery.HealthPercent),
                    ("$source", (int)battery.Source));
        }
    }

    private static void SaveSystem(SqliteConnection connection, SqliteTransaction transaction, SystemSession system) =>
        Execute(connection, transaction, """
            INSERT INTO system_sessions VALUES($id, 1, $start, $end, $data)
            ON CONFLICT(id) DO UPDATE SET end_utc=excluded.end_utc, data_json=excluded.data_json;
            """, ("$id", system.Id.ToString()), ("$start", Milliseconds(system.StartedAt)),
            ("$end", system.EndedAt?.ToUnixTimeMilliseconds()), ("$data", Serialize(system)));

    internal static void BackfillShutdownSessions(SqliteCommand candidates)
    {
        var connection = candidates.Connection!;
        var transaction = candidates.Transaction!;
        using var samples = Command(connection, transaction, $"""
            SELECT {BatteryFrameColumns}
            FROM samples s LEFT JOIN battery_samples r ON r.sample_id=s.id
                LEFT JOIN batteries b ON b.id=r.battery_id
            WHERE s.id IN ($before, $after) ORDER BY s.id, b.id;
            """);
        var before = samples.Parameters.Add("$before", SqliteType.Integer);
        var after = samples.Parameters.Add("$after", SqliteType.Integer);
        var changes = new List<EnergySession>();
        using (var rows = candidates.ExecuteReader())
        {
            while (rows.Read())
            {
                var off = Deserialize<EnergySession>(rows.GetString(0));
                before.Value = rows.GetInt64(1);
                after.Value = rows.GetInt64(2);
                using var reader = samples.ExecuteReader();
                if (ReadBatteryFrames(reader, CancellationToken.None).ToArray() is [var last, var first])
                {
                    var updated = ShutdownBatteryChange.Apply(off, last, first);
                    if (updated != off)
                        changes.Add(updated);
                }
            }
        }
        foreach (var session in changes)
            SaveSession(connection, transaction, session);
    }

    private static void SaveSession(SqliteConnection connection, SqliteTransaction transaction, EnergySession session)
    {
        Execute(connection, transaction, """
            INSERT INTO energy_sessions VALUES($id, $system, $start, $end, $machine, $power, $charge, $data)
            ON CONFLICT(id) DO UPDATE SET end_utc=excluded.end_utc, machine=excluded.machine, data_json=excluded.data_json;
            """, ("$id", session.Id.ToString()), ("$system", session.SystemId.ToString()),
            ("$start", Milliseconds(session.StartedAt)), ("$end", session.EndedAt?.ToUnixTimeMilliseconds()),
            ("$machine", (int)session.Machine), ("$power", (int)session.Power), ("$charge", (int)session.Charge),
            ("$data", Serialize(session)));
        foreach (var batteryId in session.BatteryIds)
            Execute(connection, transaction, "INSERT OR IGNORE INTO session_batteries VALUES($session, $battery);",
                ("$session", session.Id.ToString()), ("$battery", batteryId));
    }

    private static void SaveEvent(SqliteConnection connection, SqliteTransaction transaction, long utc, string kind) =>
        Execute(connection, transaction, "INSERT INTO system_events VALUES(NULL, 1, $utc, $kind);", ("$utc", utc), ("$kind", kind));

    private static void WriteSpike(SqliteConnection connection, SqliteTransaction transaction, long utc, double power) =>
        Execute(connection, transaction, """
            INSERT INTO hardware_events(utc,provider,kind,device,after_value)
            SELECT $utc,$provider,$kind,'',$watts WHERE NOT EXISTS(
                SELECT 1 FROM hardware_events WHERE kind=$kind AND utc BETWEEN $utc-60000 AND $utc);
            """, ("$utc", utc), ("$provider", (int)BatteryHistory.Contracts.HardwareProvider.Power),
            ("$kind", (int)BatteryHistory.Contracts.HardwareEventKind.PowerSpike), ("$watts", power.ToString("R", CultureInfo.InvariantCulture)));

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private static long Milliseconds(DateTimeOffset date) => date.ToUnixTimeMilliseconds();
    private static double? NullDouble(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);
    private static string? NullString(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value);
    private static T Deserialize<T>(string data) => JsonSerializer.Deserialize<T>(data) ?? throw new InvalidDataException("Null database record.");

    private static void ValidateRange(DateTimeOffset from, DateTimeOffset endExclusive, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, endExclusive);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);
    }
}
