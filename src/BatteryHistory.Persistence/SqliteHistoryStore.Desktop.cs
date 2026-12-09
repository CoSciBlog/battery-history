using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    private const long MaximumRuntimeHours = 87_660_000;

    public HistoryCatalog ReadCatalog()
    {
        using var connection = database.Open(readOnly: true);
        using var bounds = Command(connection, null, """
            SELECT min(first),max(last) FROM (
                SELECT min(utc) AS first,max(utc) AS last FROM samples
                UNION ALL SELECT min(utc),max(utc) FROM battery_rollups
            );
            """);
        using var dates = bounds.ExecuteReader();
        dates.Read();
        var first = dates.IsDBNull(0) ? (DateTimeOffset?)null : At(dates.GetInt64(0));
        var last = dates.IsDBNull(1) ? (DateTimeOffset?)null : At(dates.GetInt64(1));

        using var command = Command(connection, null, """
            SELECT id, manufacturer, model, chemistry, first_seen_utc, last_seen_utc
            FROM batteries ORDER BY last_seen_utc DESC, id LIMIT 128;
            """);
        using var reader = command.ExecuteReader();
        var batteries = new List<BatteryIdentity>();
        while (reader.Read())
            batteries.Add(new(reader.GetString(0), NullString(reader, 1), NullString(reader, 2), NullString(reader, 3),
                At(reader.GetInt64(4)), At(reader.GetInt64(5))));
        return new(first, last, [.. batteries]);
    }

    public HistorySeries ReadSeries(DateTimeOffset from, DateTimeOffset until, HistoryMetric metric, string? batteryId, int limit,
        CancellationToken cancellationToken = default)
    {
        ValidateRange(from, until, limit);
        var width = Math.Max(1L, (long)Math.Ceiling((until - from).TotalMilliseconds / limit));
        var sessions = metric is HistoryMetric.ChargedWh or HistoryMetric.DischargedWh;
        var source = sessions ? SessionEnergy(metric, batteryId) : SampleValues(metric, batteryId);
        var unavailable = metric is HistoryMetric.EstimatedRuntimeHours or HistoryMetric.EstimatedChargingHours
            ? "max(CASE WHEN value IS NULL THEN utc END) OVER (ORDER BY utc ROWS UNBOUNDED PRECEDING)" : "NULL";
        using var connection = database.Open(readOnly: true);
        using var interrupt = cancellationToken.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        cancellationToken.ThrowIfCancellationRequested();
        using var command = Command(connection, null, $"""
            WITH values_in_range(utc, value) AS ({source}),
            ordered_raw AS (SELECT *,lag(utc) OVER(ORDER BY utc) AS prev, {unavailable} AS last_missing FROM values_in_range),
            measured AS (
                SELECT utc,value,last_missing,
                    CASE WHEN utc-prev BETWEEN 1 AND 120000 AND NOT $isEnergy
                        AND coalesce(last_missing < prev,1) AND NOT EXISTS(
                        SELECT 1 FROM measurement_gaps g WHERE g.start_utc < ordered_raw.utc AND g.end_utc > ordered_raw.prev)
                        THEN (utc-prev)/1000.0 ELSE 0 END AS seconds
                FROM ordered_raw
            ),
            input AS (
                SELECT utc,value AS v,value*seconds AS weight,seconds,value AS lo,value AS hi,1 AS n,last_missing
                FROM measured WHERE value IS NOT NULL
                UNION ALL
                SELECT max(utc,$from),sum_value,weighted_value,seconds,minimum,maximum,count,NULL FROM battery_rollups
                WHERE NOT $isEnergy AND metric=$metric AND device=coalesce($battery,'') AND utc+width_ms > $from AND utc < $until
            ),
            bins AS (
                SELECT (utc-$from)/$width AS bucket, min(utc) AS first, max(utc) AS last,
                    {(sessions ? "sum(v)" : "coalesce(sum(weight)/nullif(sum(seconds),0),sum(v)/sum(n))")} AS mean,
                    min(lo) AS lo, max(hi) AS hi, sum(n) AS count, sum(seconds) AS seconds, max(last_missing) AS last_missing
                FROM input GROUP BY bucket
            ),
            ordered AS (
                SELECT *, lag(last) OVER (ORDER BY bucket) AS prev FROM bins
            )
            SELECT first, last, mean, lo, hi, count,
                NOT $isEnergy AND (
                    coalesce(ordered.last_missing > ordered.prev,0)
                    OR EXISTS (SELECT 1 FROM measurement_gaps g
                        WHERE g.start_utc < ordered.last AND g.end_utc > coalesce(ordered.prev, ordered.first))
                    OR EXISTS (SELECT 1 FROM system_events e WHERE e.utc > ordered.prev
                        AND e.utc <= ordered.last AND e.kind IN ('Suspend','ModernStandby','Hibernate','Shutdown','RecordingPaused'))
                ), seconds FROM ordered ORDER BY bucket;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$width", width), ("$battery", batteryId),
            ("$isEnergy", sessions ? 1 : 0), ("$metric", (int)metric));
        var points = new List<HistoryPoint>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                points.Add(new(At(reader.GetInt64(0)), At(reader.GetInt64(1)), reader.GetDouble(2),
                    reader.GetDouble(3), reader.GetDouble(4), (int)Math.Min(int.MaxValue, reader.GetInt64(5)), reader.GetBoolean(6),
                    reader.GetDouble(7)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var markers = Command(connection, null, """
            WITH power_phases AS (
                SELECT start_utc, coalesce(end_utc,(SELECT max(utc) FROM samples),start_utc) AS observed_end,
                    CASE WHEN power=$batteryPower THEN 'DischargingPhase'
                         WHEN charge IN ($charging,$mixed) THEN 'ChargingPhase' ELSE 'MainsPhase' END AS kind
                FROM energy_sessions WHERE machine=$awake AND power IN ($batteryPower,$mainsPower)
            )
            SELECT start, stop, kind FROM (
                SELECT start_utc AS start, end_utc AS stop, 'Gap' AS kind FROM measurement_gaps
                    WHERE start_utc < $until AND end_utc >= $from
                UNION ALL SELECT utc, NULL, kind FROM system_events WHERE utc >= $from AND utc < $until
                UNION ALL SELECT start_utc, NULL, 'Session' FROM energy_sessions WHERE start_utc >= $from AND start_utc < $until
                UNION ALL SELECT min(start_utc,observed_end), max(start_utc,observed_end), kind
                    FROM power_phases WHERE observed_end <> start_utc
                        AND min(start_utc,observed_end) < $until AND max(start_utc,observed_end) >= $from
            ) ORDER BY start DESC LIMIT 96;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)),
            ("$awake", (int)MachinePowerState.Awake), ("$batteryPower", (int)PowerSource.Battery),
            ("$mainsPower", (int)PowerSource.External), ("$charging", (int)ChargeState.Charging), ("$mixed", (int)ChargeState.Mixed));
        using var markerReader = markers.ExecuteReader();
        var result = new List<HistoryMarker>();
        while (markerReader.Read())
            result.Add(new(At(markerReader.GetInt64(0)), markerReader.IsDBNull(1) ? null : At(markerReader.GetInt64(1)),
                markerReader.GetString(2)));
        return new([.. points], [.. result]);
    }

    private static string SampleValues(HistoryMetric metric, string? battery)
    {
        var source = battery is null ? "samples s" : "samples s JOIN battery_samples r ON r.sample_id=s.id AND r.battery_id=$battery";
        var percent = battery is null ? "json_extract(s.total_json,'$.Percent')" : "r.percent";
        var remaining = battery is null ? "json_extract(s.total_json,'$.RemainingWh')" : "r.remaining_wh";
        var power = battery is null ? "json_extract(s.total_json,'$.PowerW')" : "r.power_w";
        var full = battery is null ? "json_extract(s.total_json,'$.FullWh')" : "r.full_wh";
        var design = battery is null ? "json_extract(s.total_json,'$.DesignWh')" : "r.design_wh";
        var health = $"CASE WHEN {full} > 0 AND {design} > 0 THEN 100.0*{full}/{design} END";
        var value = metric switch
        {
            HistoryMetric.Percent => percent,
            HistoryMetric.RemainingWh => remaining,
            HistoryMetric.PowerW => power,
            HistoryMetric.FullWh => full,
            HistoryMetric.Health => health,
            HistoryMetric.Wear => $"max(0,100-({health}))",
            HistoryMetric.VoltageV when battery is not null => "r.voltage_v",
            HistoryMetric.CurrentA when battery is not null => "CASE WHEN r.voltage_v > 0 THEN r.power_w/r.voltage_v END",
            HistoryMetric.TemperatureC when battery is not null => "r.temperature_c",
            HistoryMetric.EstimatedRuntimeHours => RuntimeHoursSql("s.power_source", remaining, power,
                battery is null ? "s.system_remaining_seconds" : "r.driver_seconds", preferReported: battery is not null),
            HistoryMetric.EstimatedChargingHours => ChargingHoursSql("s.power_source", full, remaining, power),
            _ => "NULL"
        };
        return $"SELECT s.utc, {value} FROM {source} WHERE s.utc >= $from AND s.utc < $until";
    }

    private static string RuntimeHoursSql(string source, string remaining, string power, string reported, bool preferReported)
    {
        var calculatedHours = $"CASE WHEN {remaining} >= 0 AND {power} < 0 THEN 1.0 * {remaining} / -{power} END";
        var reportedHours = $"CASE WHEN {reported} >= 0 THEN {reported} / 3600.0 END";
        var hours = preferReported ? $"coalesce({reportedHours},{calculatedHours})" : $"coalesce({calculatedHours},{reportedHours})";
        return $"CASE WHEN {source} = {(int)PowerSource.Battery} AND {hours} BETWEEN 0 AND {MaximumRuntimeHours} THEN {hours} END";
    }

    private static string ChargingHoursSql(string source, string full, string remaining, string power)
    {
        var hours = $"(1.0 * ({full} - {remaining}) / {power})";
        return $"""
            CASE WHEN {source} = {(int)PowerSource.External} AND {remaining} >= 0 AND {power} > 0
                AND {hours} BETWEEN 0 AND {MaximumRuntimeHours} THEN {hours} END
            """;
    }

    private static string SessionEnergy(HistoryMetric metric, string? battery)
    {
        if (battery is not null)
            return "SELECT NULL, NULL WHERE 0";
        var path = metric == HistoryMetric.ChargedWh ? "$.ChargedWh" : "$.DischargedWh";
        return $"""
            SELECT end_utc, json_extract(data_json,'{path}') FROM energy_sessions
            WHERE end_utc >= $from AND end_utc < $until AND json_extract(data_json,'{path}') > 0
            """;
    }

    public SessionPage FindSessions(DateTimeOffset from, DateTimeOffset until, SessionFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ValidateRange(from, until, limit);
        var kind = filter.Kind switch
        {
            SessionKind.Charging => "e.charge = 2",
            SessionKind.Discharging => "e.charge = 3",
            SessionKind.Standby => "e.machine IN (1,2,3)",
            SessionKind.External => "e.power = 2",
            SessionKind.Off => "e.machine = 4",
            SessionKind.OnBattery => "e.machine = 0 AND e.power = 1",
            SessionKind.ActiveCharging => "e.machine = 0 AND e.power = 2 AND e.charge IN (2,4)",
            SessionKind.OnMains => "e.machine = 0 AND e.power = 2 AND e.charge NOT IN (2,4)",
            SessionKind.Sleep => "e.machine IN (1,2)",
            SessionKind.Hibernate => "e.machine = 3",
            SessionKind.Awake => "e.machine = 0 AND e.power = 0",
            _ => "1"
        };
        var order = filter.Order switch
        {
            SessionOrder.Oldest => "e.start_utc, e.id",
            SessionOrder.Longest => "elapsed DESC, e.start_utc DESC, e.id",
            SessionOrder.Energy => "energy DESC, e.start_utc DESC, e.id",
            SessionOrder.Power => "watts DESC, e.start_utc DESC, e.id",
            _ => "e.start_utc DESC, e.id"
        };

        using var connection = database.Open(readOnly: true);
        using var interrupt = cancellationToken.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        cancellationToken.ThrowIfCancellationRequested();
        using var command = Command(connection, null, $"""
            SELECT e.data_json, a.note, a.tags,
                json_extract(e.data_json, '$.ElapsedSeconds') AS elapsed,
                json_extract(e.data_json, '$.ChargedWh')+json_extract(e.data_json, '$.DischargedWh') AS energy,
                abs(json_extract(e.data_json, '$.AverageW')) AS watts
            FROM energy_sessions e LEFT JOIN session_annotations a ON a.session_id=e.id
            WHERE min(e.start_utc, coalesce(e.end_utc, e.start_utc)) < $until
                AND (e.end_utc IS NULL OR max(e.start_utc,e.end_utc) >= $from)
                AND ({kind}) AND ($seconds IS NULL OR elapsed >= $seconds)
                AND ($wh IS NULL OR energy >= $wh) AND ($watts IS NULL OR watts >= $watts)
                AND ($peakCharge IS NULL OR json_extract(e.data_json, '$.PeakChargeW') >= $peakCharge)
                AND ($peakDischarge IS NULL OR json_extract(e.data_json, '$.PeakDischargeW') >= $peakDischarge)
                AND ($battery IS NULL OR EXISTS (SELECT 1 FROM session_batteries b
                    WHERE b.session_id=e.id AND b.battery_id=$battery))
                AND ($search IS NULL OR instr(lower(e.id),lower($search)) > 0
                    OR instr(lower(coalesce(a.note,'')),lower($search)) > 0
                    OR instr(lower(coalesce(a.tags,'')),lower($search)) > 0)
            ORDER BY {order} LIMIT $limit OFFSET $offset;
            """, ("$from", Milliseconds(from)), ("$until", Milliseconds(until)), ("$battery", filter.BatteryId),
            ("$search", filter.Search), ("$seconds", filter.MinimumMinutes * 60), ("$wh", filter.MinimumWh),
            ("$watts", filter.MinimumWatts), ("$peakCharge", filter.MinimumChargeWatts),
            ("$peakDischarge", filter.MinimumDischargeWatts), ("$limit", limit + 1), ("$offset", (long)limit * filter.Page));
        using var reader = command.ExecuteReader();
        var rows = new List<SessionDetails>();
        while (rows.Count < limit && reader.Read())
            rows.Add(new(Deserialize<EnergySession>(reader.GetString(0)),
                reader.IsDBNull(1) ? null : new(reader.GetString(1), reader.GetString(2))));
        return new([.. rows], reader.Read());
    }

    public SessionDetails? FindSession(Guid id)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT e.data_json, a.note, a.tags FROM energy_sessions e
            LEFT JOIN session_annotations a ON a.session_id=e.id WHERE e.id=$id;
            """, ("$id", id.ToString()));
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(Deserialize<EnergySession>(reader.GetString(0)),
            reader.IsDBNull(1) ? null : new(reader.GetString(1), reader.GetString(2))) : null;
    }

    public bool SaveAnnotation(Guid id, SessionAnnotation annotation)
    {
        using var connection = database.Open();
        using var command = Command(connection, null, """
            INSERT INTO session_annotations(session_id, note, tags)
            SELECT id, $note, $tags FROM energy_sessions WHERE id=$id
            ON CONFLICT(session_id) DO UPDATE SET note=excluded.note, tags=excluded.tags;
            """, ("$id", id.ToString()), ("$note", annotation.Note.Trim()), ("$tags", annotation.Tags.Trim()));
        return command.ExecuteNonQuery() == 1;
    }

    private static DateTimeOffset At(long timestamp) => DateTimeOffset.FromUnixTimeMilliseconds(timestamp);
}
