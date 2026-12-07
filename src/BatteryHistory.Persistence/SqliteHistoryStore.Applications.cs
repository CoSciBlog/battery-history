using System.Globalization;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    public void WriteProcesses(string owner, string boot, int session, DateTimeOffset at, IReadOnlyList<ProcessObservation> processes)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var capture = Milliseconds(at);
        foreach (var process in processes)
        {
            var (group, category) = ApplicationIdentity.Group(process.Executable);
            using var upsertApplication = Command(connection, transaction, """
                INSERT INTO tracked_applications(owner,executable,category) VALUES($owner,$group,$category)
                ON CONFLICT(owner,executable) DO UPDATE SET category=CASE WHEN manual=0 THEN excluded.category ELSE category END
                RETURNING id;
                """, ("$owner", owner), ("$group", group), ("$category", (int)category));
            var app = Convert.ToInt64(upsertApplication.ExecuteScalar(), CultureInfo.InvariantCulture);
            using var upsertProcess = Command(connection, transaction, """
                INSERT INTO tracked_processes(application_id,boot,windows_session,pid,started_utc,executable,last_utc,ended_utc)
                VALUES($app,$boot,$session,$pid,$start,$executable,$last,$end)
                ON CONFLICT(application_id,boot,windows_session,pid,started_utc) DO UPDATE SET
                    last_utc=max(last_utc,excluded.last_utc),ended_utc=coalesce(ended_utc,excluded.ended_utc)
                RETURNING id;
                """, ("$app", app), ("$boot", boot), ("$session", session), ("$pid", process.Pid),
                ("$start", Milliseconds(process.StartedAt)), ("$executable", process.Executable),
                ("$last", capture), ("$end", process.EndedAt?.ToUnixTimeMilliseconds()));
            var identity = Convert.ToInt64(upsertProcess.ExecuteScalar(), CultureInfo.InvariantCulture);
            if (process.EndedAt is null || process.ObservedSeconds > 0)
                Execute(connection, transaction, """
                    INSERT OR IGNORE INTO application_resources VALUES
                    ($id,$utc,$seconds,$foreground,$cpu,$gpu,$ram,$vram,$read,$written);
                    """, ("$id", identity), ("$utc", capture), ("$seconds", process.ObservedSeconds),
                    ("$foreground", process.ForegroundSeconds), ("$cpu", process.CpuPercent), ("$gpu", process.GpuPercent),
                    ("$ram", process.MemoryMiB), ("$vram", process.DedicatedGpuMiB), ("$read", process.ReadKiB), ("$written", process.WrittenKiB));
        }
        transaction.Commit();
    }

    public ApplicationPage ReadApplications(string owner, DateTimeOffset from, DateTimeOffset until, ApplicationFilter filter,
        int limit, CancellationToken token)
    {
        ValidateRange(from, until, limit);
        var order = filter.Sort switch
        {
            ApplicationSort.Runtime => "running DESC",
            ApplicationSort.Cpu => "cpu DESC",
            ApplicationSort.Gpu => "gpu DESC",
            ApplicationSort.Memory => "ram DESC",
            ApplicationSort.Name => "a.executable COLLATE NOCASE",
            _ => "foreground DESC"
        };
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, $"""
            WITH scope AS (
                SELECT id FROM tracked_applications
                WHERE owner=$owner AND ($category IS NULL OR category=$category)
                    AND ($search IS NULL OR instr(lower(executable),lower($search))>0 OR instr(lower(custom_category),lower($search))>0)
            ),
            raw_intervals AS (
                SELECT p.application_id AS app, r.utc,
                    max(r.seconds) AS seconds, sum(r.foreground) AS foreground,
                    min(100,sum(r.cpu)) AS cpu, max(r.gpu) AS gpu, sum(r.ram_mib) AS ram, sum(r.vram_mib) AS vram,
                    sum(r.read_kib) AS read_kib, sum(r.written_kib) AS written_kib
                FROM scope JOIN tracked_processes p ON p.application_id=scope.id
                    JOIN application_resources r ON r.process_id=p.id
                    WHERE r.utc >= $from AND r.utc < $until
                GROUP BY p.application_id,r.utc
            ),
            intervals AS (
                SELECT app,seconds,foreground,cpu*seconds AS cpu_weighted,CASE WHEN cpu IS NULL THEN 0 ELSE seconds END cpu_seconds,
                    cpu AS cpu_peak,gpu*seconds AS gpu_weighted,CASE WHEN gpu IS NULL THEN 0 ELSE seconds END gpu_seconds,
                    gpu AS gpu_peak,ram,vram,read_kib,written_kib FROM raw_intervals
                UNION ALL SELECT application_id,seconds,foreground,cpu_weighted,cpu_seconds,cpu_peak,gpu_weighted,gpu_seconds,
                    gpu_peak,ram,vram,read_kib,written_kib
                FROM application_rollups JOIN scope ON scope.id=application_id WHERE utc+width_ms > $from AND utc < $until
            )
            SELECT a.id,a.executable,a.category,a.custom_category,
                sum(i.seconds) AS running,sum(i.foreground) AS foreground,
                sum(i.cpu_weighted)/nullif(sum(i.cpu_seconds),0) AS cpu,max(i.cpu_peak),
                sum(i.gpu_weighted)/nullif(sum(i.gpu_seconds),0) AS gpu,max(i.gpu_peak),
                max(i.ram) AS ram,max(i.vram),sum(i.read_kib),sum(i.written_kib),
                (SELECT count(*) FROM tracked_processes p WHERE p.application_id=a.id AND p.started_utc < $until
                    AND p.last_utc >= $from)
            FROM intervals i JOIN tracked_applications a ON a.id=i.app
            GROUP BY a.id ORDER BY {order},a.id LIMIT $limit OFFSET $offset;
            """, ("$owner", owner), ("$category", (int?)filter.Category), ("$search", filter.Search),
            ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$limit", limit + 1), ("$offset", (long)limit * filter.Page));
        using var reader = command.ExecuteReader();
        var rows = new List<ApplicationSummary>();
        while (rows.Count < limit && reader.Read())
            rows.Add(new(reader.GetInt64(0), reader.GetString(1), (ApplicationCategory)reader.GetInt32(2), NullString(reader, 3),
                reader.GetDouble(4), reader.GetDouble(5), NullDouble(reader, 6), NullDouble(reader, 7), NullDouble(reader, 8),
                NullDouble(reader, 9), NullDouble(reader, 10), NullDouble(reader, 11), NullDouble(reader, 12), NullDouble(reader, 13),
                reader.GetInt32(14)));
        return new([.. rows], reader.Read());
    }

    public ApplicationDetails ReadApplication(string owner, long applicationId, DateTimeOffset from, DateTimeOffset until,
        CancellationToken token)
    {
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        var start = Milliseconds(from);
        var stop = Milliseconds(until);
        using var command = Command(connection, null, """
            SELECT p.pid,p.executable,p.started_utc,p.ended_utc,p.last_utc,p.windows_session,
                coalesce(sum(r.seconds),0),coalesce(sum(r.foreground),0)
            FROM tracked_applications a JOIN tracked_processes p ON p.application_id=a.id
                LEFT JOIN application_resources r ON r.process_id=p.id AND r.utc >= $from AND r.utc < $until
            WHERE a.owner=$owner AND a.id=$id AND p.started_utc < $until AND p.last_utc >= $from
            GROUP BY p.id ORDER BY p.last_utc DESC,p.id LIMIT 96;
            """, ("$owner", owner), ("$id", applicationId), ("$from", start), ("$until", stop));
        var processes = new List<ProcessSummary>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                processes.Add(new(reader.GetInt32(0), reader.GetString(1), At(reader.GetInt64(2)),
                    reader.IsDBNull(3) ? null : At(reader.GetInt64(3)), At(reader.GetInt64(4)), reader.GetInt32(5),
                    reader.GetDouble(6), reader.GetDouble(7)));
        }
        token.ThrowIfCancellationRequested();
        using var activity = Command(connection, null, """
            WITH raw_samples AS (
                SELECT r.utc,max(r.seconds) AS elapsed,sum(r.foreground) AS foreground,min(100,sum(r.cpu)) AS cpu,max(r.gpu) AS gpu
                FROM tracked_applications a JOIN tracked_processes p ON p.application_id=a.id
                    JOIN application_resources r ON r.process_id=p.id
                WHERE a.owner=$owner AND a.id=$id AND r.utc >= $from AND r.utc < $until GROUP BY r.utc
            ),
            samples AS (
                SELECT utc,elapsed,foreground,cpu*elapsed AS cpu_weighted,CASE WHEN cpu IS NULL THEN 0 ELSE elapsed END cpu_seconds,
                    gpu*elapsed AS gpu_weighted,CASE WHEN gpu IS NULL THEN 0 ELSE elapsed END gpu_seconds FROM raw_samples
                UNION ALL SELECT max(r.utc,$from),r.seconds,r.foreground,r.cpu_weighted,r.cpu_seconds,r.gpu_weighted,r.gpu_seconds
                FROM application_rollups r JOIN tracked_applications a ON a.id=r.application_id
                WHERE a.owner=$owner AND a.id=$id AND r.utc+r.width_ms > $from AND r.utc < $until
            )
            SELECT max(utc),sum(elapsed),sum(foreground),
                sum(cpu_weighted)/nullif(sum(cpu_seconds),0),sum(gpu_weighted)/nullif(sum(gpu_seconds),0)
            FROM samples GROUP BY (utc-$from)/$width ORDER BY max(utc);
            """, ("$owner", owner), ("$id", applicationId), ("$from", start), ("$until", stop),
            ("$width", Math.Max(1L, (long)Math.Ceiling((stop - start) / 96d))));
        using var rows = activity.ExecuteReader();
        var timeline = new List<ApplicationActivity>();
        while (rows.Read())
            timeline.Add(new(At(rows.GetInt64(0)), rows.GetDouble(1), rows.GetDouble(2), NullDouble(rows, 3), NullDouble(rows, 4)));
        return new([.. processes], [.. timeline]);
    }

    public bool SaveClassification(string owner, ApplicationClassification classification)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, """
            UPDATE tracked_applications SET category=$category,custom_category=$custom,manual=1 WHERE id=$id AND owner=$owner;
            """, ("$id", classification.Id), ("$category", (int)classification.Category),
            ("$custom", string.IsNullOrWhiteSpace(classification.CustomCategory) ? null : classification.CustomCategory.Trim()),
            ("$owner", owner));
        return command.ExecuteNonQuery() == 1;
    }

    public ApplicationEvent[] ReadApplicationEvents(string owner, DateTimeOffset from, DateTimeOffset until, int limit,
        CancellationToken token)
    {
        ValidateRange(from, until, limit);
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            WITH children AS (
                SELECT p.started_utc,p.ended_utc,a.executable FROM tracked_applications a
                JOIN tracked_processes p ON p.application_id=a.id WHERE a.owner=$owner
                AND p.started_utc < $until AND p.last_utc >= $from
            )
            SELECT at,executable,started FROM (
                SELECT started_utc AS at,executable,1 AS started FROM children WHERE started_utc >= $from
                UNION ALL SELECT ended_utc,executable,0 FROM children WHERE ended_utc >= $from AND ended_utc < $until
            ) ORDER BY at DESC LIMIT $limit;
            """, ("$owner", owner), ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$limit", limit));
        using var reader = command.ExecuteReader();
        var result = new List<ApplicationEvent>();
        while (reader.Read())
            result.Add(new(At(reader.GetInt64(0)), reader.GetString(1), reader.GetBoolean(2)));
        return [.. result];
    }

    public void DeleteApplications(string owner, TelemetryPreferences preferences)
    {
        using var connection = database.Open();
        Execute(connection, null, "PRAGMA secure_delete=ON;");
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            Execute(connection, transaction, "DELETE FROM tracked_applications WHERE owner=$owner;", ("$owner", owner));
            Execute(connection, transaction, """
                INSERT INTO settings VALUES($key,$value) ON CONFLICT(key) DO UPDATE SET value_json=excluded.value_json;
                """, ("$key", TelemetrySettingKey), ("$value", Serialize(preferences)));
            transaction.Commit();
        }
        Execute(connection, null, "PRAGMA wal_checkpoint(PASSIVE);");
    }
}
