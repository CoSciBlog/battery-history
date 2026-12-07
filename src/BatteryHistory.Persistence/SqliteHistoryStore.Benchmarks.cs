using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    public BenchmarkRun? GetBenchmark(Guid id)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, "SELECT data_json FROM benchmark_runs WHERE id=$id;", ("$id", id.ToString("D")));
        return command.ExecuteScalar() is string json ? Deserialize<BenchmarkRun>(json) : null;
    }

    public BenchmarkRun[] ReadBenchmarks(DateTimeOffset from, DateTimeOffset until, int limit)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT data_json FROM benchmark_runs WHERE started_utc >= $from AND started_utc < $until
            ORDER BY started_utc DESC,id LIMIT $limit;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$limit", Math.Clamp(limit, 1, 128)));
        using var rows = command.ExecuteReader();
        var runs = new List<BenchmarkRun>();
        while (rows.Read())
            runs.Add(Deserialize<BenchmarkRun>(rows.GetString(0)));
        return [.. runs];
    }

    public BenchmarkRun[] RecoverBenchmarks()
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, "SELECT data_json FROM benchmark_runs WHERE state IN (0,1);");
        using var rows = command.ExecuteReader();
        var runs = new List<BenchmarkRun>();
        while (rows.Read())
            runs.Add(Deserialize<BenchmarkRun>(rows.GetString(0)));
        return [.. runs];
    }

    public BenchmarkRun? NextBenchmarkToFinalize()
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT data_json FROM benchmark_runs
            WHERE state=2 OR (state=4 AND json_type(data_json,'$.Metrics')='null')
            ORDER BY state,started_utc LIMIT 1;
            """);
        return command.ExecuteScalar() is string json ? Deserialize<BenchmarkRun>(json) : null;
    }

    public void SaveBenchmark(BenchmarkRun run)
    {
        using var connection = database.Open();
        Execute(connection, null, """
            INSERT INTO benchmark_runs VALUES($id,$at,$state,$json)
            ON CONFLICT(id) DO UPDATE SET state=excluded.state,data_json=excluded.data_json;
            """, ("$id", run.Id.ToString("D")), ("$at", Milliseconds(run.Started)), ("$state", (int)run.State), ("$json", Serialize(run)));
    }

    public void AddBenchmarkFrames(Guid run, IReadOnlyList<PresentFrame> frames)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var id = run.ToString("D");
        using var count = Command(connection, transaction, "SELECT count(*) FROM benchmark_frames WHERE benchmark_id=$id;", ("$id", id));
        var remaining = 300_000 - (long)count.ExecuteScalar()!;
        using var insert = Command(connection, transaction, "INSERT OR IGNORE INTO benchmark_frames VALUES($id,$at,$ms);",
            ("$id", id), ("$at", 0L), ("$ms", 0d));
        insert.Prepare();
        foreach (var frame in frames.Take((int)Math.Max(0, remaining)))
        {
            insert.Parameters["$at"].Value = frame.At.UtcTicks;
            insert.Parameters["$ms"].Value = frame.Milliseconds;
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public PresentFrame[] ReadBenchmarkFrames(Guid run, CancellationToken token)
    {
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            SELECT utc_ticks,milliseconds FROM benchmark_frames WHERE benchmark_id=$id ORDER BY utc_ticks LIMIT 300000;
            """, ("$id", run.ToString("D")));
        using var reader = command.ExecuteReader();
        var result = new List<PresentFrame>();
        while (reader.Read())
            result.Add(new(new DateTimeOffset(reader.GetInt64(0), TimeSpan.Zero), reader.GetDouble(1)));
        return [.. result];
    }

    public BenchmarkPower[] ReadBenchmarkPower(BenchmarkInterval interval, CancellationToken token)
    {
        if (interval.End is not DateTimeOffset end)
            return [];
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            SELECT utc,json_extract(total_json,'$.PowerW'),power_source,presence,unavailable_interfaces,
                (SELECT group_concat(battery_id,' ') FROM battery_samples r WHERE r.sample_id=s.id)
            FROM samples s WHERE utc >= $start AND utc <= $end ORDER BY utc,id LIMIT 90000;
            """, ("$start", Milliseconds(interval.Start)), ("$end", Milliseconds(end)));
        using var reader = command.ExecuteReader();
        var result = new List<BenchmarkPower>();
        while (reader.Read())
        {
            result.Add(new(At(reader.GetInt64(0)), NullDouble(reader, 1), reader.GetInt32(2) == (int)PowerSource.Battery &&
                reader.GetInt32(3) == (int)BatteryPresence.Present && reader.GetInt32(4) == 0,
                NullString(reader, 5)?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? []));
        }
        return [.. result];
    }
}
