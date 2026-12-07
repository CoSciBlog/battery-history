using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BatteryHistory.Contracts;

public enum CollectorOperation
{
    Status = 1, Current, Batteries, History, CurrentSession, Sessions, SystemSessions, Settings, Capabilities, EndSession,
    Overview, Catalog, Series, SessionPage, SessionDetails, SaveAnnotation, SetRecording,
    Hardware, HardwareSeries, HardwareEvents, TelemetryPreferences, SaveTelemetryPreferences, SubmitInteractive,
    Applications, ApplicationDetails, ClassifyApplication, DeleteApplicationHistory,
    HistoricalStatistics, Forecasts, SessionAnalysis, EnergyInsights, ApplicationEvents,
    Benchmarks, BenchmarkDetails, ActiveBenchmark, ControlBenchmark, SubmitBenchmarkFrames,
    BeginReportImport, AppendReportImport, CommitReportImport, ImportedReports, ImportedReportRows, CreateBackup, ListBackups, RestoreBackup
}

public sealed record CollectorRequest(int Version, CollectorOperation Operation,
    DateTimeOffset? From = null, DateTimeOffset? Until = null, int Limit = 60,
    HistoryMetric Metric = HistoryMetric.Percent, string? BatteryId = null, SessionFilter? Filter = null,
    Guid? SessionId = null, SessionAnnotation? Annotation = null, RecordingPreference? Recording = null,
    HardwareSeriesQuery? HardwareSeries = null, TelemetryPreferences? Telemetry = null,
    InteractiveTelemetry? Interactive = null, ApplicationFilter? Applications = null, long? ApplicationId = null,
    ApplicationClassification? Classification = null, BenchmarkCommand? Benchmark = null, FrameBatch? Frames = null,
    BatteryReportHeader? ReportHeader = null, ImportChunk? Import = null, int Offset = 0, string? Backup = null);

public sealed record CollectorReply(int Version, string? Error, JsonElement? Data)
{
    public T? ReadData<T>() => Data is JsonElement data ? data.Deserialize<T>(CollectorProtocol.Json) : default;
}

public static class CollectorProtocol
{
    public const int Version = 1;
    public const int MaximumMessageBytes = 262144;
    public const int MaximumPageSize = 128;
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 32,
        Converters = { new JsonStringEnumConverter() }
    };

    public static CollectorReply Success<T>(T value) => new(Version, null, JsonSerializer.SerializeToElement(value, Json));
    public static CollectorReply Failure(string code) => new(Version, code, null);

    public static async ValueTask<T> ReadAsync<T>(Stream stream, CancellationToken cancellationToken)
    {
        var prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, cancellationToken).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (length is <= 0 or > MaximumMessageBytes)
            throw new InvalidDataException("Invalid collector frame length.");
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(payload, Json) ?? throw new InvalidDataException("Empty collector message.");
    }

    public static async ValueTask WriteAsync<T>(Stream stream, T value, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (payload.Length > MaximumMessageBytes)
            throw new InvalidDataException("Collector frame exceeds the limit.");
        var prefix = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, payload.Length);
        await stream.WriteAsync(prefix, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
