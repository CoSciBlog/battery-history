using BatteryHistory.Contracts;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    private const long Minute = 60_000;
    private const long Hour = 3_600_000;

    public void CompactTelemetry(DateTimeOffset now, RetentionPreference policy, int maximumGapSeconds, CancellationToken token)
    {
        if (!policy.IsValid())
            throw new ArgumentOutOfRangeException(nameof(policy));
        var tiers = new (long Source, long Target, DateTimeOffset Cut)[]
        {
            (0, Minute, now.AddDays(-policy.RawDays)),
            (Minute, 5 * Minute, now.AddDays(-policy.MinuteDays)),
            (5 * Minute, Hour, now.AddDays(-policy.FiveMinuteDays)),
            (Hour, 24 * Hour, now.AddDays(-policy.HourDays))
        };
        foreach (var (source, target, cut) in tiers)
        {
            var cutoff = Milliseconds(cut);
            cutoff -= cutoff % target;
            CompactTable("hardware_readings", "hardware_rollups", InsertHardware, source, target, cutoff, maximumGapSeconds, token);
            CompactTable("samples", "battery_rollups", InsertBattery, source, target, cutoff, maximumGapSeconds, token);
            CompactTable("application_resources", "application_rollups", InsertApplications, source, target, cutoff, maximumGapSeconds, token);
        }
    }

    private void CompactTable(string raw, string rollups, string insert, long source, long target, long cutoff,
        int maximumGapSeconds, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var connection = database.Open();
        var table = source == 0 ? raw : rollups;
        var filter = source == 0 ? "utc >= 0 AND utc < $end" : "width_ms=$source AND utc >= 0 AND utc < $end";
        using (var probe = Command(connection, null, $"SELECT min(utc) FROM {table} WHERE {filter};", ("$end", cutoff), ("$source", source)))
        {
            if (probe.ExecuteScalar() is not long)
                return;
        }

        using var interrupt = token.Register(() => SQLitePCL.raw.sqlite3_interrupt(connection.Handle!));
        using var transaction = connection.BeginTransaction(deferred: false);
        using var select = Command(connection, transaction, $"SELECT min(utc) FROM {table} WHERE {filter};",
            ("$end", cutoff), ("$source", source));
        if (select.ExecuteScalar() is not long first)
            return;
        var start = first - first % target;
        var end = Math.Min(cutoff, start + Math.Max(2 * Hour, target));
        if (end <= start)
            return;
        token.ThrowIfCancellationRequested();
        Execute(connection, transaction, insert, ("$start", start), ("$end", end), ("$width", target), ("$source", source),
            ("$gap", maximumGapSeconds * 1000L), ("$following", end + maximumGapSeconds * 1000L));
        token.ThrowIfCancellationRequested();
        Execute(connection, transaction, $"DELETE FROM {table} WHERE {filter} AND utc >= $start;",
            ("$end", end), ("$source", source), ("$start", start));
        transaction.Commit();
    }

    private const string InsertHardware = """
        WITH entries AS (
            SELECT provider,device,metric,utc,value AS v,value*seconds AS w,seconds,value AS lo,value AS hi,1 AS n,confidence
            FROM hardware_readings WHERE $source=0 AND utc >= $start AND utc < $end
            UNION ALL
            SELECT provider,device,metric,utc,sum_value,weighted_value,seconds,minimum,maximum,count,confidence
            FROM hardware_rollups WHERE width_ms=$source AND utc >= $start AND utc < $end
        )
        INSERT INTO hardware_rollups
        SELECT provider,device,metric,utc/$width*$width,$width,sum(v),sum(w),sum(seconds),min(lo),max(hi),sum(n),max(confidence)
        FROM entries GROUP BY provider,device,metric,utc/$width
        ON CONFLICT(provider,device,metric,width_ms,utc) DO UPDATE SET
            sum_value=sum_value+excluded.sum_value,weighted_value=weighted_value+excluded.weighted_value,
            seconds=seconds+excluded.seconds,minimum=min(minimum,excluded.minimum),maximum=max(maximum,excluded.maximum),
            count=count+excluded.count,confidence=max(confidence,excluded.confidence);
        """;

    private const string InsertBattery = """
        WITH metrics(metric) AS (VALUES(0),(1),(2),(3),(4),(5),(6),(7),(8)),
        frames(utc,device,percent,remaining,power,voltage,temperature,full,design,quality) AS (
            SELECT utc,'',json_extract(total_json,'$.Percent'),json_extract(total_json,'$.RemainingWh'),
                json_extract(total_json,'$.PowerW'),NULL,NULL,json_extract(total_json,'$.FullWh'),
                json_extract(total_json,'$.DesignWh'),coalesce(json_extract(total_json,'$.Quality'),0)
            FROM samples WHERE $source=0 AND utc >= $start AND utc < $following
            UNION ALL
            SELECT s.utc,r.battery_id,r.percent,r.remaining_wh,r.power_w,r.voltage_v,r.temperature_c,r.full_wh,r.design_wh,r.quality
            FROM samples s JOIN battery_samples r ON s.id=r.sample_id WHERE $source=0 AND s.utc >= $start AND s.utc < $following
        ),
        preceding AS (
            SELECT *,lead(utc) OVER(PARTITION BY device ORDER BY utc) AS next FROM frames
        ),
        wide AS (
            SELECT device,metric,utc,quality,CASE metric
                WHEN 0 THEN percent WHEN 1 THEN remaining WHEN 2 THEN power WHEN 3 THEN voltage
                WHEN 4 THEN CASE WHEN voltage>0 THEN power/voltage END WHEN 5 THEN temperature WHEN 6 THEN full
                WHEN 7 THEN CASE WHEN full>0 AND design>0 THEN 100.0*full/design END
                WHEN 8 THEN CASE WHEN full>0 AND design>0 THEN max(0,100-100.0*full/design) END
                END AS value,
                CASE WHEN next-utc BETWEEN 1 AND $gap AND NOT EXISTS
                    (SELECT 1 FROM measurement_gaps g WHERE g.start_utc < preceding.next AND g.end_utc > preceding.utc)
                    THEN (next-utc)/1000.0 ELSE 0 END AS seconds
            FROM preceding CROSS JOIN metrics WHERE utc < $end
        ),
        entries AS (
            SELECT device,metric,utc,value AS v,value*seconds AS w,seconds,value AS lo,value AS hi,1 AS n,quality
            FROM wide WHERE value IS NOT NULL
            UNION ALL
            SELECT device,metric,utc,sum_value,weighted_value,seconds,minimum,maximum,count,quality
            FROM battery_rollups WHERE width_ms=$source AND utc >= $start AND utc < $end
        )
        INSERT INTO battery_rollups
        SELECT device,metric,utc/$width*$width,$width,sum(v),sum(w),sum(seconds),min(lo),max(hi),sum(n),
            max(quality & 1)|max(quality & 2)|max(quality & 4)|max(quality & 8)|max(quality & 16)|max(quality & 32)
        FROM entries GROUP BY device,metric,utc/$width
        ON CONFLICT(device,metric,width_ms,utc) DO UPDATE SET
            sum_value=sum_value+excluded.sum_value,weighted_value=weighted_value+excluded.weighted_value,
            seconds=seconds+excluded.seconds,minimum=min(minimum,excluded.minimum),maximum=max(maximum,excluded.maximum),
            count=count+excluded.count,quality=quality|excluded.quality;
        """;

    private const string InsertApplications = """
        WITH raw_intervals AS (
            SELECT p.application_id,r.utc,max(r.seconds) AS seconds,sum(r.foreground) AS foreground,
                min(100,sum(r.cpu)) AS cpu,max(r.gpu) AS gpu,sum(r.ram_mib) AS ram,sum(r.vram_mib) AS vram,
                sum(r.read_kib) AS read_kib,sum(r.written_kib) AS written_kib
            FROM application_resources r JOIN tracked_processes p ON p.id=r.process_id
            WHERE $source=0 AND r.utc >= $start AND r.utc < $end GROUP BY p.application_id,r.utc
        ),
        entries AS (
            SELECT application_id,utc,seconds,foreground,cpu*seconds AS cpu_weighted,CASE WHEN cpu IS NULL THEN 0 ELSE seconds END cpu_seconds,
                cpu AS cpu_peak,gpu*seconds AS gpu_weighted,CASE WHEN gpu IS NULL THEN 0 ELSE seconds END gpu_seconds,gpu AS gpu_peak,
                ram,vram,read_kib,written_kib,1 AS n FROM raw_intervals
            UNION ALL
            SELECT application_id,utc,seconds,foreground,cpu_weighted,cpu_seconds,cpu_peak,gpu_weighted,gpu_seconds,gpu_peak,
                ram,vram,read_kib,written_kib,count FROM application_rollups WHERE width_ms=$source AND utc >= $start AND utc < $end
        )
        INSERT INTO application_rollups
        SELECT application_id,utc/$width*$width,$width,sum(seconds),sum(foreground),sum(cpu_weighted),sum(cpu_seconds),max(cpu_peak),
            sum(gpu_weighted),sum(gpu_seconds),max(gpu_peak),max(ram),max(vram),sum(read_kib),sum(written_kib),sum(n)
        FROM entries GROUP BY application_id,utc/$width
        ON CONFLICT(application_id,width_ms,utc) DO UPDATE SET
            seconds=seconds+excluded.seconds,foreground=foreground+excluded.foreground,
            cpu_weighted=CASE WHEN cpu_weighted IS NULL AND excluded.cpu_weighted IS NULL THEN NULL
                ELSE coalesce(cpu_weighted,0)+coalesce(excluded.cpu_weighted,0) END,
            cpu_seconds=cpu_seconds+excluded.cpu_seconds,cpu_peak=coalesce(max(cpu_peak,excluded.cpu_peak),cpu_peak,excluded.cpu_peak),
            gpu_weighted=CASE WHEN gpu_weighted IS NULL AND excluded.gpu_weighted IS NULL THEN NULL
                ELSE coalesce(gpu_weighted,0)+coalesce(excluded.gpu_weighted,0) END,
            gpu_seconds=gpu_seconds+excluded.gpu_seconds,gpu_peak=coalesce(max(gpu_peak,excluded.gpu_peak),gpu_peak,excluded.gpu_peak),
            ram=coalesce(max(ram,excluded.ram),ram,excluded.ram),vram=coalesce(max(vram,excluded.vram),vram,excluded.vram),
            read_kib=CASE WHEN read_kib IS NULL AND excluded.read_kib IS NULL THEN NULL ELSE coalesce(read_kib,0)+coalesce(excluded.read_kib,0) END,
            written_kib=CASE WHEN written_kib IS NULL AND excluded.written_kib IS NULL THEN NULL ELSE coalesce(written_kib,0)+coalesce(excluded.written_kib,0) END,
            count=count+excluded.count;
        """;
}
