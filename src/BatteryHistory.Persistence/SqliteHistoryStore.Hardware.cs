using System.Globalization;
using BatteryHistory.Contracts;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    private const string TelemetrySettingKey = "telemetry.v1";

    public TelemetryPreferences ReadPreferences()
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, "SELECT value_json FROM settings WHERE key=$key;", ("$key", TelemetrySettingKey));
        return command.ExecuteScalar() is string json && Deserialize<TelemetryPreferences>(json) is { } stored && stored.IsValid()
            ? stored : TelemetryPreferences.Default();
    }

    public void SavePreferences(TelemetryPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (!preferences.IsValid())
            throw new ArgumentException("Telemetry preferences are outside their supported limits.", nameof(preferences));
        using var connection = database.Open();
        Execute(connection, null, """
            INSERT INTO settings VALUES($key,$value)
            ON CONFLICT(key) DO UPDATE SET value_json=excluded.value_json;
            """, ("$key", TelemetrySettingKey), ("$value", Serialize(preferences)));
    }

    public void WriteHardware(HardwareFrame frame, double intervalSeconds)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var utc = Milliseconds(frame.At);
        var kind = (int)frame.Provider;
        var state = ReadHardwareState(connection, transaction, kind);
        var hadSource = state.Remove(("", -1), out var oldAvailability);
        var availability = frame.Status.ToString();
        if (hadSource && !string.Equals(oldAvailability, availability, StringComparison.Ordinal))
            WriteHardwareEvent(connection, transaction, utc, kind,
                frame.Status == ProviderAvailability.Available ? HardwareEventKind.SourceRecovered : HardwareEventKind.SourceUnavailable,
                null, "", null, null);
        if (!hadSource || oldAvailability != availability)
            UpdateHardwareState(connection, transaction, utc, kind, "", -1, availability);
        if (frame.Status == ProviderAvailability.Available)
        {
            foreach (var value in frame.Values)
            {
                if (HardwareMetrics.IsState(value.Metric))
                {
                    var setting = value.Text ?? value.Number?.ToString("R", CultureInfo.InvariantCulture);
                    if (setting is not null && (!state.TryGetValue((value.Device, (int)value.Metric), out var old) || old != setting))
                    {
                        var change = old is null && value.Metric == HardwareMetric.DisplayName
                            ? HardwareEventKind.DeviceAdded : HardwareEventKind.SettingChanged;
                        WriteHardwareEvent(connection, transaction, utc, kind, change, value.Metric, value.Device, old, setting);
                        UpdateHardwareState(connection, transaction, utc, kind, value.Device, (int)value.Metric, setting);
                    }
                }
                if (value.Number is double number && double.IsFinite(number) && HardwareMetrics.IsNumericSeries(value.Metric))
                    Execute(connection, transaction, """
                        INSERT OR IGNORE INTO hardware_readings VALUES($p,$device,$metric,$utc,$number,$seconds,$confidence);
                        """, ("$p", kind), ("$device", value.Device), ("$metric", (int)value.Metric), ("$utc", utc),
                        ("$number", number), ("$seconds", intervalSeconds), ("$confidence", (int)value.Confidence));
            }

            if (frame.Provider == HardwareProvider.Display && frame.Values.Any(value => value.Metric == HardwareMetric.DisplayCount))
            {
                var detected = frame.Values.Where(item => item.Metric == HardwareMetric.DisplayName)
                    .Select(item => item.Device).ToHashSet(StringComparer.Ordinal);
                foreach (var (key, old) in state)
                {
                    if (key.Metric != (int)HardwareMetric.DisplayName || detected.Contains(key.Device))
                        continue;
                    WriteHardwareEvent(connection, transaction, utc, kind, HardwareEventKind.DeviceRemoved,
                        HardwareMetric.DisplayName, key.Device, old, null);
                    Execute(connection, transaction, "DELETE FROM hardware_state WHERE provider=$p AND device=$d;",
                        ("$p", kind), ("$d", key.Device));
                }
            }
        }
        transaction.Commit();
    }

    private static Dictionary<(string Device, int Metric), string> ReadHardwareState(SqliteConnection connection,
        SqliteTransaction transaction, int provider)
    {
        using var command = Command(connection, transaction, "SELECT device,metric,value FROM hardware_state WHERE provider=$p;",
            ("$p", provider));
        using var reader = command.ExecuteReader();
        var result = new Dictionary<(string, int), string>();
        while (reader.Read())
            result.Add((reader.GetString(0), reader.GetInt32(1)), reader.GetString(2));
        return result;
    }

    private static void UpdateHardwareState(SqliteConnection connection, SqliteTransaction transaction, long utc, int provider,
        string device, int metric, string value) =>
        Execute(connection, transaction, """
            INSERT INTO hardware_state VALUES($p,$device,$metric,$value,$utc)
            ON CONFLICT(provider,device,metric) DO UPDATE SET value=excluded.value,utc=excluded.utc;
            """, ("$p", provider), ("$device", device), ("$metric", metric), ("$value", value), ("$utc", utc));

    private static void WriteHardwareEvent(SqliteConnection connection, SqliteTransaction transaction, long utc, int provider,
        HardwareEventKind kind, HardwareMetric? metric, string device, string? before, string? after) =>
        Execute(connection, transaction, """
            INSERT INTO hardware_events(utc,provider,kind,metric,device,before_value,after_value)
            VALUES($utc,$provider,$kind,$metric,$device,$before,$after);
            """, ("$utc", utc), ("$provider", provider), ("$kind", (int)kind), ("$metric", (int?)metric),
            ("$device", device), ("$before", before), ("$after", after));

    public HardwareEvent[] ReadHardwareEvents(DateTimeOffset from, DateTimeOffset until, int limit)
    {
        ValidateRange(from, until, limit);
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT utc,provider,kind,metric,device,before_value,after_value FROM hardware_events
            WHERE utc >= $start AND utc < $end ORDER BY utc DESC,id DESC LIMIT $limit;
            """, ("$start", Milliseconds(from)), ("$end", Milliseconds(until)), ("$limit", limit));
        using var reader = command.ExecuteReader();
        var result = new List<HardwareEvent>();
        while (reader.Read())
            result.Add(new(At(reader.GetInt64(0)), (HardwareProvider)reader.GetInt32(1), (HardwareEventKind)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : (HardwareMetric)reader.GetInt32(3), reader.GetString(4),
                NullString(reader, 5), NullString(reader, 6)));
        return [.. result];
    }

    public HistorySeries ReadHardwareSeries(DateTimeOffset from, DateTimeOffset until, HardwareSeriesQuery query, int limit,
        CancellationToken token)
    {
        ValidateRange(from, until, limit);
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        token.ThrowIfCancellationRequested();
        using var command = Command(connection, null, """
            WITH input AS (
                SELECT utc,value AS sum_value,value*seconds AS weighted,seconds,value AS lo,value AS hi,1 AS n
                FROM hardware_readings WHERE provider=$provider AND metric=$metric AND device=$device
                    AND utc >= $start AND utc < $end
                UNION ALL
                SELECT max(utc,$start),sum_value,weighted_value,seconds,minimum,maximum,count
                FROM hardware_rollups WHERE provider=$provider AND metric=$metric AND device=$device
                    AND utc+width_ms > $start AND utc < $end
            )
            SELECT min(utc),max(utc),coalesce(sum(weighted)/nullif(sum(seconds),0),sum(sum_value)/sum(n)),
                min(lo),max(hi),sum(n),sum(seconds)
            FROM input GROUP BY (utc-$start)/$width ORDER BY min(utc);
            """, ("$provider", (int)query.Provider), ("$metric", (int)query.Metric), ("$device", query.Device),
            ("$start", Milliseconds(from)), ("$end", Milliseconds(until)),
            ("$width", Math.Max(1L, (long)Math.Ceiling((until - from).TotalMilliseconds / limit))));
        using var reader = command.ExecuteReader();
        var points = new List<HistoryPoint>();
        var last = (DateTimeOffset?)null;
        while (reader.Read())
        {
            var start = At(reader.GetInt64(0));
            var end = At(reader.GetInt64(1));
            points.Add(new(start, end, reader.GetDouble(2), reader.GetDouble(3), reader.GetDouble(4),
                (int)Math.Min(int.MaxValue, reader.GetInt64(5)), last is DateTimeOffset previous &&
                    (start - previous).TotalSeconds > Math.Max(310, (until - from).TotalSeconds / limit * 2),
                reader.GetDouble(6)));
            last = end;
        }
        return new([.. points], []);
    }
}
