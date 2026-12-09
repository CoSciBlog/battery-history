namespace BatteryHistory.Contracts;

public sealed record HistoryExportRequest(int Version, DateTimeOffset? From = null, DateTimeOffset? Until = null,
    Guid? SessionId = null)
{
    public bool IsValid() => SessionId is not null
        ? SessionId != Guid.Empty && From is null && Until is null
        : From is null ? Until is null : Until is not null && From < Until;
}

public sealed record HistoryExportChunk(string Csv, int Rows, bool Complete = false);
