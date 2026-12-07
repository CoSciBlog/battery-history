using BatteryHistory.Application;
using BatteryHistory.Contracts;

namespace BatteryHistory.Persistence;

public sealed partial class SqliteHistoryStore
{
    public ImportOutcome SaveReport(BatteryReportHeader header, IReadOnlyList<ReportReading> rows, DateTimeOffset now)
    {
        if (!BatteryReportParser.Valid(header) || rows.Count != header.Rows || rows.Any(row => !BatteryReportParser.Valid(row)))
            throw new ArgumentException("The import contains invalid rows.", nameof(rows));
        var fingerprint = BatteryReportParser.Fingerprint(header, rows);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var duplicate = Command(connection, transaction,
            "SELECT id,imported_utc FROM imported_reports WHERE fingerprint=$key;", ("$key", fingerprint)))
        using (var existing = duplicate.ExecuteReader())
        {
            if (existing.Read())
                return new(Guid.ParseExact(existing.GetString(0), "D"), true, rows.Count, At(existing.GetInt64(1)));
        }
        var id = Guid.NewGuid();
        var key = id.ToString("D");
        Execute(connection, transaction, "INSERT INTO imported_reports VALUES($id,$key,$at,'WindowsBatteryReportXml',$meta);",
            ("$id", key), ("$key", fingerprint), ("$at", Milliseconds(now)), ("$meta", Serialize(header)));
        using var insert = Command(connection, transaction, "INSERT INTO imported_report_rows VALUES($id,$position,$row);",
            ("$id", key), ("$position", 0), ("$row", ""));
        insert.Prepare();
        for (var index = 0; index < rows.Count; index++)
        {
            insert.Parameters["$position"].Value = index;
            insert.Parameters["$row"].Value = Serialize(rows[index]);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
        return new(id, false, rows.Count, now);
    }

    public ImportedReport[] ReadReports(int limit)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT id,imported_utc,source,metadata_json FROM imported_reports ORDER BY imported_utc DESC,id LIMIT $limit;
            """, ("$limit", Math.Clamp(limit, 1, 50)));
        using var reader = command.ExecuteReader();
        var result = new List<ImportedReport>();
        while (reader.Read())
            result.Add(new(Guid.ParseExact(reader.GetString(0), "D"), At(reader.GetInt64(1)), reader.GetString(2),
                Deserialize<BatteryReportHeader>(reader.GetString(3))));
        return [.. result];
    }

    public ReportReading[] ReadReportRows(Guid id, int offset, int limit)
    {
        using var connection = database.Open(readOnly: true);
        using var command = Command(connection, null, """
            SELECT row_json FROM imported_report_rows WHERE report_id=$id AND position >= $offset ORDER BY position LIMIT $limit;
            """, ("$id", id.ToString("D")), ("$offset", offset), ("$limit", Math.Clamp(limit, 1, 128)));
        using var reader = command.ExecuteReader();
        var result = new List<ReportReading>();
        while (reader.Read())
            result.Add(Deserialize<ReportReading>(reader.GetString(0)));
        return [.. result];
    }
}
