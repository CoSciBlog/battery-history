using BatteryHistory.Application;
using BatteryHistory.Contracts;

namespace BatteryHistory.Collector;

internal sealed class ReportImportStaging(IReportArchive archive, TimeProvider clock)
{
    private StagedReport? _staged;

    internal Guid? Begin(BatteryReportHeader header)
    {
        if (!BatteryReportParser.Valid(header) || header.Rows == 0 && header.Batteries.Length == 0)
            return null;
        var id = Guid.NewGuid();
        _staged = new(id, header, clock.GetUtcNow().AddMinutes(3), []);
        return id;
    }

    internal bool Append(ImportChunk chunk)
    {
        var pending = Find(chunk.StagingId);
        if (pending is null || chunk.Offset != pending.Rows.Count || chunk.Readings is not { Length: > 0 and <= 128 } ||
            pending.Rows.Count + chunk.Readings.Length > pending.Header.Rows || chunk.Readings.Any(item => !BatteryReportParser.Valid(item)))
            return false;
        pending.Rows.AddRange(chunk.Readings);
        return true;
    }

    internal ImportOutcome? Commit(Guid id)
    {
        var pending = Find(id);
        if (pending is null || pending.Rows.Count != pending.Header.Rows)
            return null;
        var result = archive.SaveReport(pending.Header, pending.Rows, clock.GetUtcNow());
        _staged = null;
        return result;
    }

    private StagedReport? Find(Guid id)
    {
        if (_staged is { } pending && pending.Expires <= clock.GetUtcNow())
            _staged = null;
        return _staged?.Id == id ? _staged : null;
    }

    private sealed record StagedReport(Guid Id, BatteryReportHeader Header, DateTimeOffset Expires, List<ReportReading> Rows);
}
