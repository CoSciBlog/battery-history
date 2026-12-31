using System.Globalization;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;

namespace BatteryHistory.Desktop;

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ResourceManager _resources = new();
    private readonly ResourceContext _context;
    private readonly ResourceMap _strings;
    private readonly CollectorPipeClient _client;
    private CultureInfo _culture;

    public ShellViewModel(CollectorPipeClient client, DesktopPreferences preferences)
    {
        _client = client;
        Preferences = preferences;
        _context = _resources.CreateResourceContext();
        _strings = _resources.MainResourceMap.GetSubtree("Resources");
        _culture = CultureInfo.CurrentCulture;
        UpdateLanguage();
    }

    [ObservableProperty]
    public partial string PageTitle { get; set; } = "";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "";

    [ObservableProperty]
    public partial CollectorOverview? Overview { get; set; }

    public DesktopPreferences Preferences { get; set; }
    public HistoryCatalog? Catalog { get; private set; }
    public HardwareOverview? Hardware { get; private set; }
    public string? ConnectionError { get; private set; }
    public string Text(string key) => _strings.GetValue(key, _context).ValueAsString;
    public string Format(string key, params object?[] values) => string.Format(_culture, Text(key), values);
    public string EnumText(Enum value) => Text(value.GetType().Name + value);
    public string Number(double? value, string unit = "")
    {
        if (value is not double number || !double.IsFinite(number))
            return Text("Unknown");
        return unit.Length == 0 ? number.ToString("0.##", _culture)
            : Format("WithUnit", number.ToString("0.##", _culture), unit);
    }

    public string Date(DateTimeOffset? value) => value?.ToLocalTime().ToString("g", _culture) ?? Text("Unknown");
    public string Time(DateTimeOffset value, bool includeDay, bool includeSeconds = false) =>
        value.ToLocalTime().ToString(includeDay ? includeSeconds ? "G" : "g" : includeSeconds ? "T" : "t", _culture);

    internal string SessionTimes(EnergySession session)
    {
        var start = Time(session.StartedAt, includeDay: true, includeSeconds: true);
        var end = session.EndedAt is { } ended
            ? Time(ended, includeDay: ended.LocalDateTime.Date != session.StartedAt.LocalDateTime.Date, includeSeconds: true)
            : Text("Ongoing");
        return $"{start} – {end}";
    }

    internal string SessionBatteryRow(EnergySession session)
    {
        var levels = session.StartPercent.HasValue || session.EndPercent.HasValue
            ? Format("SessionBatteryRow", Number(session.StartPercent, "%"), Number(session.EndPercent, "%")) : "";
        if (session.Machine != MachinePowerState.Off)
            return levels;
        var change = ShutdownChange(session);
        return levels.Length == 0 ? change : $"{levels} · {change}";
    }

    internal string ShutdownChange(EnergySession session)
    {
        var changes = new List<string>(2);
        if (session.PercentChange is double percent)
            changes.Add(Signed(percent, Text("PercentagePoints")));
        if (session.EndWh - session.StartWh is double energy)
            changes.Add(Signed(energy, "Wh"));
        return changes.Count == 0 ? Text("ShutdownChangeUnknown")
            : Format("ShutdownChange", string.Join(" · ", changes));

        string Signed(double change, string unit) =>
            Format("WithUnit", change.ToString("+0.##;-0.##;0", _culture), unit);
    }

    public string Duration(double? seconds, bool hoursAndMinutesOnly = false)
    {
        if (seconds is not double value || !double.IsFinite(value) || value < 0 || value > 315_576_000_000)
            return Text("Unknown");
        var duration = TimeSpan.FromSeconds(value);
        if (hoursAndMinutesOnly)
            return Format("DurationHours", (long)duration.TotalHours, duration.Minutes);
        return duration.TotalDays >= 1 ? Format("DurationDays", duration.Days, duration.Hours, duration.Minutes)
            : duration.TotalHours >= 1 ? Format("DurationHours", duration.Hours, duration.Minutes)
            : Format("DurationMinutes", duration.Minutes, duration.Seconds);
    }

    internal string[] TraySummaryRows(int? systemPercent)
    {
        var overview = ConnectionError is null ? Overview : null;
        var snapshot = overview?.Live?.Snapshot;
        var total = snapshot?.Total;
        var watts = total?.PowerW is double power && double.IsFinite(power) ? Math.Max(0, -power) : (double?)null;
        return
        [
            Format("TooltipRow", Text("TrayBatteryLevel"), Number(systemPercent ?? total?.Percent, "%")),
            Format("TooltipRow", Text("TrayDischargeRate"), Number(watts, "W")),
            Format("TooltipRow", Text("TrayRemainingTime"), Duration(total?.RemainingSeconds ?? snapshot?.SystemRemainingSeconds)),
            Format("TooltipRow", Text("TraySessionStart"), Date(overview?.Session?.StartedAt))
        ];
    }

    public string Quality(DataQuality quality) => quality == DataQuality.Unavailable ? EnumText(quality)
        : string.Join(", ", Enum.GetValues<DataQuality>().Where(flag => flag != DataQuality.Unavailable && quality.HasFlag(flag))
            .Select(flag => EnumText(flag)));

    public string BatteryName(BatteryIdentity battery) => BatteryName(battery.Manufacturer, battery.Model);
    public string BatteryName(string? maker, string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
            return string.IsNullOrWhiteSpace(maker) ? Text("Battery") : maker;
        return string.IsNullOrWhiteSpace(maker) || model.Contains(maker, StringComparison.OrdinalIgnoreCase)
            ? model : $"{maker} {model}";
    }

    public void UpdateLanguage()
    {
        _context.QualifierValues["Language"] = Preferences.Language.Length == 0
            ? CultureInfo.CurrentUICulture.Name : Preferences.Language;
        _culture = Preferences.Language.Length == 0 ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(Preferences.Language);
    }

    public async Task RefreshAsync(CancellationToken token)
    {
        try
        {
            Overview = await RequestAsync<CollectorOverview>(new(CollectorProtocol.Version, CollectorOperation.Overview), token);
            ConnectionError = null;
        }
        catch (CollectorUnavailableException error)
        {
            ConnectionError = error.Code;
        }
        UpdateStatus();
    }

    public void UpdateStatus()
    {
        var overview = Overview;
        StatusText = Text(ConnectionError is not null ? overview?.Live is null ? "CollectorUnavailable" : "Disconnected"
            : overview?.WriteError is not null ? "StorageError"
            : overview?.Recording.Paused == true ? "Paused"
            : overview?.Database.LastHeartbeat is DateTimeOffset heartbeat &&
                DateTimeOffset.UtcNow - heartbeat > TimeSpan.FromMinutes(6) ? "Stale"
            : overview is null ? "Connecting" : "Recording");
    }

    public async Task RefreshCatalogAsync(CancellationToken token) =>
        Catalog = await RequestAsync<HistoryCatalog>(new(CollectorProtocol.Version, CollectorOperation.Catalog), token);

    internal async Task<HardwareOverview> ReadHardwareAsync(CancellationToken token) =>
        Hardware = await RequestAsync<HardwareOverview>(new(CollectorProtocol.Version, CollectorOperation.Hardware), token);

    internal Task<HistorySeries> HardwareSeriesAsync(HistoryWindow range, HardwareSeriesQuery series, CancellationToken token) =>
        RequestAsync<HistorySeries>(new(CollectorProtocol.Version, CollectorOperation.HardwareSeries, range.Start, range.End,
            CollectorProtocol.MaximumPageSize, HardwareSeries: series), token);

    internal Task<HistorySeries> SeriesAsync(HistoryWindow range, HistoryMetric metric, string? battery, CancellationToken token) =>
        RequestAsync<HistorySeries>(new(CollectorProtocol.Version, CollectorOperation.Series, range.Start, range.End,
            CollectorProtocol.MaximumPageSize, metric, battery), token);

    internal async Task<HistorySeries?> ReadOptionalSeriesAsync(HistoryWindow range, HistoryMetric metric, string? battery,
        CancellationToken token)
    {
        try
        {
            return await SeriesAsync(range, metric, battery, token);
        }
        catch (CollectorUnavailableException exception) when (exception.Code == "invalid-request")
        {
            // Older collectors can still provide the battery level series.
            return null;
        }
    }

    internal async Task<long> CopyHistoryExportAsync(HistoryExportRequest request, TextWriter destination, CancellationToken token)
    {
        var (rows, error) = await _client.CopyHistoryExportAsync(request, destination, token).ConfigureAwait(false);
        return error is null ? rows : throw new CollectorUnavailableException(error);
    }

    public async Task<T> RequestAsync<T>(CollectorRequest request, CancellationToken token)
    {
        try
        {
            var result = await _client.RequestAsync(request, token);
            if (result.Error is not null)
                throw new CollectorUnavailableException(result.Error);
            return result.ReadData<T>() ?? throw new CollectorUnavailableException("no-data");
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            throw new CollectorUnavailableException("unavailable");
        }
    }

    public static string Unit(HistoryMetric metric) => metric switch
    {
        HistoryMetric.Percent or HistoryMetric.Health or HistoryMetric.Wear => "%",
        HistoryMetric.PowerW => "W", HistoryMetric.VoltageV => "V", HistoryMetric.CurrentA => "A",
        HistoryMetric.TemperatureC => "°C",
        HistoryMetric.EstimatedRuntimeHours or HistoryMetric.EstimatedChargingHours => "h", _ => "Wh"
    };
}

public sealed class CollectorUnavailableException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
