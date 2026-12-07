using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    public EnergySession[] ReadAnalysisSessions(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken token)
    {
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            SELECT data_json FROM energy_sessions WHERE start_utc < $until AND (end_utc IS NULL OR end_utc >= $from)
            ORDER BY start_utc DESC,id LIMIT $limit;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$limit", Math.Clamp(limit, 1, 8192)));
        using var reader = command.ExecuteReader();
        var values = new List<EnergySession>();
        while (reader.Read())
            values.Add(Deserialize<EnergySession>(reader.GetString(0)));
        return [.. values];
    }

    public PowerReading[] ReadPowerReadings(DateTimeOffset from, DateTimeOffset until, CancellationToken token)
    {
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            SELECT utc,json_extract(total_json,'$.PowerW') FROM samples
                WHERE utc >= $start AND utc <= $end ORDER BY utc,id LIMIT 4200;
            """, ("$start", Milliseconds(from)), ("$end", Milliseconds(until)));
        using var reader = command.ExecuteReader();
        var result = new List<PowerReading>();
        while (reader.Read())
        {
            // A NaN sentinel exists only in this calculation. Its interval cannot contribute to a forecast.
            result.Add(new(At(reader.GetInt64(0)), reader.IsDBNull(1) ? double.NaN : reader.GetDouble(1)));
        }
        return [.. result];
    }

    public string? ReadHardwareSetting(HardwareProvider provider, HardwareMetric metric, DateTimeOffset at)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT after_value FROM hardware_events WHERE provider=$provider AND metric=$metric AND device=''
                AND utc <= $at ORDER BY utc DESC,id DESC LIMIT 1;
            """, ("$provider", (int)provider), ("$metric", (int)metric), ("$at", Milliseconds(at)));
        return command.ExecuteScalar() as string;
    }

    public (int? Cycles, double? First, double? Last) HealthSummary(DateTimeOffset from, DateTimeOffset until)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            WITH points AS (
                SELECT battery_id,full_wh,design_wh,cycle_count,
                    row_number() OVER(PARTITION BY battery_id ORDER BY utc,sample_id) AS first,
                    row_number() OVER(PARTITION BY battery_id ORDER BY utc DESC,sample_id DESC) AS last
                FROM battery_health WHERE utc >= $from AND utc < $until
            )
            SELECT CASE WHEN count(*) FILTER(WHERE last=1)=1 THEN max(cycle_count) FILTER(WHERE last=1) END,
                100.0*sum(full_wh) FILTER(WHERE first=1 AND full_wh>0 AND design_wh>0)
                    /nullif(sum(design_wh) FILTER(WHERE first=1 AND full_wh>0 AND design_wh>0),0),
                100.0*sum(full_wh) FILTER(WHERE last=1 AND full_wh>0 AND design_wh>0)
                    /nullif(sum(design_wh) FILTER(WHERE last=1 AND full_wh>0 AND design_wh>0),0)
            FROM points;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)));
        using var reader = command.ExecuteReader();
        return reader.Read() ? (reader.IsDBNull(0) ? null : reader.GetInt32(0), NullDouble(reader, 1), NullDouble(reader, 2)) : default;
    }
}
