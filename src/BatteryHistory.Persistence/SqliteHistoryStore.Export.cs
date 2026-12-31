using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed record HistoryExportRow(DateTimeOffset Timestamp, DateTimeOffset? IntervalEnd, string BatteryId,
    string Metric, double? Value, double? Minimum, double? Maximum, long Count, double? CoveredSeconds, DataQuality Quality);

public sealed partial class SqliteHistoryStore
{
    public IEnumerable<HistoryExportRow> ReadExport(HistoryExportRequest request, DateTimeOffset now, CancellationToken token)
    {
        if (!request.IsValid())
            throw new ArgumentException("Invalid history export selection.", nameof(request));

        token.ThrowIfCancellationRequested();
        using var connection = database.Open(readOnly: true);
        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        using var transaction = connection.BeginTransaction(deferred: true);
        var (from, until, off) = ExportBounds(connection, transaction, request, now);
        if (off is not null)
        {
            if (off.PercentChange is double percent)
                yield return new(off.StartedAt, off.EndedAt, "", "NetPercentagePoints", percent, null, null, 2, 0, off.Quality);
            if (off.EndWh - off.StartWh is double energy)
                yield return new(off.StartedAt, off.EndedAt, "", "NetWh", energy, null, null, 2, 0, off.Quality);
            yield break;
        }

        // Keep the same read snapshot across both queries while retention can compact new intervals.
        using (var command = Command(connection, transaction, """
            SELECT utc, width_ms, device, metric, coalesce(weighted_value/nullif(seconds,0),sum_value/count),
                minimum, maximum, count, seconds, quality FROM battery_rollups
            WHERE utc < $until AND utc + width_ms > $from
            ORDER BY width_ms, utc, device, metric;
            """, ("$from", from), ("$until", until)))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                var utc = reader.GetInt64(0);
                yield return new(At(utc), At(utc + reader.GetInt64(1)), reader.GetString(2),
                    ((HistoryMetric)reader.GetInt32(3)).ToString(), reader.GetDouble(4), reader.GetDouble(5),
                    reader.GetDouble(6), reader.GetInt64(7), reader.GetDouble(8), (DataQuality)reader.GetInt32(9));
            }
        }

        using var raw = Command(connection, transaction, $"""
            SELECT {BatteryFrameColumns}
            FROM samples s LEFT JOIN battery_samples r ON r.sample_id=s.id
                LEFT JOIN batteries b ON b.id=r.battery_id
            WHERE s.utc >= $from AND s.utc < $until ORDER BY s.utc, s.id, r.battery_id;
            """, ("$from", from), ("$until", until));
        using var frames = raw.ExecuteReader();
        foreach (var frame in ReadBatteryFrames(frames, token))
        {
            var total = frame.Total;
            var onBattery = frame.Power == PowerSource.Battery;
            var onMains = frame.Power == PowerSource.External;
            foreach (var row in ExportMeasurements(frame.CapturedAt, "", total.Quality, total.Percent, total.RemainingWh,
                total.FullWh, total.DesignWh, total.PowerW, seconds: frame.SystemRemainingSeconds,
                runtimeSeconds: onBattery ? total.RemainingSeconds ?? frame.SystemRemainingSeconds : null,
                chargingSeconds: onMains && total.RemainingWh >= 0 ? total.ChargingSeconds : null))
                yield return row;

            foreach (var pack in frame.Batteries)
            {
                foreach (var row in ExportMeasurements(frame.CapturedAt, pack.Id, pack.Quality, pack.Percent, pack.RemainingWh,
                    pack.FullWh, pack.DesignWh, pack.PowerW, pack.VoltageV, pack.CurrentA, pack.TemperatureC,
                    pack.CycleCount, pack.DriverRemainingSeconds, onBattery ? pack.RemainingSeconds : null,
                    onMains && pack.RemainingWh >= 0 ? pack.ChargingSeconds : null))
                    yield return row;
            }
        }
    }

    private static (long From, long Until, EnergySession? Off) ExportBounds(SqliteConnection connection, SqliteTransaction transaction,
        HistoryExportRequest request, DateTimeOffset now)
    {
        if (request.SessionId is not Guid sessionId)
            return (request.From is { } from ? Milliseconds(from) : long.MinValue,
                request.Until is { } until ? Milliseconds(until) : long.MaxValue, null);

        using var command = Command(connection, transaction, "SELECT start_utc, end_utc, machine, data_json FROM energy_sessions WHERE id=$id;",
            ("$id", sessionId.ToString()));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new KeyNotFoundException("The selected energy session was not found.");
        var start = reader.GetInt64(0);
        var end = reader.IsDBNull(1) ? Milliseconds(now) : reader.GetInt64(1);
        // Include the boundary reading, as in the session details chart.
        return (Math.Min(start, end), Math.Max(start, end) + 1,
            (MachinePowerState)reader.GetInt32(2) == MachinePowerState.Off ? Deserialize<EnergySession>(reader.GetString(3)) : null);
    }

    private static IEnumerable<HistoryExportRow> ExportMeasurements(DateTimeOffset timestamp, string batteryId, DataQuality quality,
        double? percent, double? remaining, double? full, double? design, double? power,
        double? voltage = null, double? current = null, double? temperature = null, int? cycles = null, double? seconds = null,
        double? runtimeSeconds = null, double? chargingSeconds = null)
    {
        var health = BatteryMath.Health(full, design);
        (string Metric, double? Value)[] measurements =
        [
            (nameof(HistoryMetric.Percent), percent), (nameof(HistoryMetric.RemainingWh), remaining),
            (nameof(HistoryMetric.FullWh), full), ("DesignWh", design), (nameof(HistoryMetric.PowerW), power),
            (nameof(HistoryMetric.VoltageV), voltage), (nameof(HistoryMetric.CurrentA), current),
            (nameof(HistoryMetric.TemperatureC), temperature), ("CycleCount", cycles),
            (nameof(HistoryMetric.Health), health), (nameof(HistoryMetric.Wear), health is { } level ? Math.Max(0, 100 - level) : null),
            (batteryId.Length == 0 ? "SystemRemainingSeconds" : "DriverRemainingSeconds", seconds),
            (nameof(HistoryMetric.EstimatedRuntimeHours), EstimateHours(runtimeSeconds)),
            (nameof(HistoryMetric.EstimatedChargingHours), EstimateHours(chargingSeconds))
        ];
        foreach (var (metric, value) in measurements)
        {
            if (value is double number && double.IsFinite(number))
                yield return new(timestamp, null, batteryId, metric, number, null, null, 1, null, quality);
        }

        static double? EstimateHours(double? seconds)
        {
            var hours = seconds / 3600;
            return hours is >= 0 and <= MaximumRuntimeHours ? hours : null;
        }
    }
}
