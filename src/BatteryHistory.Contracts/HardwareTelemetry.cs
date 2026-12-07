namespace BatteryHistory.Contracts;

public enum HardwareProvider { Cpu, Gpu, Ram, Vram, Disk, Display, Wifi, Bluetooth, Wwan, Ethernet, Power, Sensors, Usb }
public enum HardwareMetric
{
    CpuUsage, CpuCoreUsage, CpuClock, CpuAverageClock, CpuMaker, CpuModel, CpuCores, CpuThreads, CpuThrottle,
    GpuUsage, GpuEngineUsage, GpuModel, GpuMaker, GpuActive, VramUsed, VramShared, VramCommitted,
    RamUsed, RamAvailable, RamTotal, RamUsage, DiskRead, DiskWrite, DiskUsage,
    DisplayCount, DisplayName, DisplayWidth, DisplayHeight, DisplayRefresh, DisplayScale, DisplayBrightness,
    DisplayInternal, DisplayHdr, DisplayOn, DisplayVariableRefresh,
    InterfaceCount, Connected, Enabled, Signal, Received, Sent, FlightMode,
    PowerScheme, PowerSchemes, PowerSource, EnergySaver, PerformanceMode, CpuMinimum, CpuMaximum,
    PlatformTemperature, UsbCount, UsbType, DisplayDynamicRefresh, CpuTemperature, GpuTemperature
}

public enum ReadingConfidence { Measured, Calculated, Reported, Configured }
public enum ProviderAvailability { Disabled, Pending, Available, Unavailable }
public enum HardwareEventKind { SettingChanged, DeviceAdded, DeviceRemoved, SourceUnavailable, SourceRecovered, PowerSpike, BatteriesChanged }

public sealed record HardwareValue(HardwareMetric Metric, string Device, double? Number, string? Text = null,
    ReadingConfidence Confidence = ReadingConfidence.Reported);

public sealed record HardwareFrame(HardwareProvider Provider, DateTimeOffset At, ProviderAvailability Status,
    HardwareValue[] Values, string? Source = null);

public sealed record HardwareEvent(DateTimeOffset At, HardwareProvider Provider, HardwareEventKind Kind,
    HardwareMetric? Metric, string Device, string? Before, string? After);

public sealed record HardwareSeriesQuery(HardwareProvider Provider, HardwareMetric Metric, string Device);

public sealed record ProviderPreference(HardwareProvider Provider, bool Enabled, int Seconds);

public static class HardwareMetrics
{
    public static bool IsState(HardwareMetric metric) => metric is
        HardwareMetric.CpuMaker or HardwareMetric.CpuModel or HardwareMetric.CpuCores or HardwareMetric.CpuThreads
        or HardwareMetric.GpuMaker or HardwareMetric.GpuModel or HardwareMetric.DisplayCount or HardwareMetric.DisplayName
        or HardwareMetric.DisplayWidth or HardwareMetric.DisplayHeight or HardwareMetric.DisplayRefresh or HardwareMetric.DisplayScale
        or HardwareMetric.DisplayBrightness or HardwareMetric.DisplayInternal or HardwareMetric.DisplayHdr or HardwareMetric.DisplayOn
        or HardwareMetric.DisplayVariableRefresh or HardwareMetric.DisplayDynamicRefresh or HardwareMetric.InterfaceCount or HardwareMetric.Connected or HardwareMetric.Enabled
        or HardwareMetric.FlightMode or HardwareMetric.PowerScheme or HardwareMetric.PowerSchemes or HardwareMetric.PowerSource
        or HardwareMetric.EnergySaver or HardwareMetric.PerformanceMode or HardwareMetric.CpuMinimum or HardwareMetric.CpuMaximum
        or HardwareMetric.UsbCount or HardwareMetric.UsbType;

    public static bool IsNumericSeries(HardwareMetric metric) => !IsState(metric) ||
        metric is HardwareMetric.DisplayBrightness or HardwareMetric.DisplayRefresh or HardwareMetric.Connected or HardwareMetric.Enabled;

    public static string Unit(HardwareMetric metric) => metric switch
    {
        HardwareMetric.CpuUsage or HardwareMetric.CpuCoreUsage or HardwareMetric.CpuThrottle or HardwareMetric.GpuUsage
            or HardwareMetric.GpuEngineUsage or HardwareMetric.RamUsage or HardwareMetric.DiskUsage or HardwareMetric.DisplayScale
            or HardwareMetric.DisplayBrightness or HardwareMetric.CpuMinimum or HardwareMetric.CpuMaximum => "%",
        HardwareMetric.Signal => "dBm",
        HardwareMetric.CpuClock or HardwareMetric.CpuAverageClock => "MHz",
        HardwareMetric.RamUsed or HardwareMetric.RamAvailable or HardwareMetric.RamTotal or HardwareMetric.VramUsed
            or HardwareMetric.VramShared or HardwareMetric.VramCommitted => "MiB",
        HardwareMetric.DiskRead or HardwareMetric.DiskWrite or HardwareMetric.Received or HardwareMetric.Sent => "KiB/s",
        HardwareMetric.DisplayRefresh => "Hz",
        HardwareMetric.PlatformTemperature or HardwareMetric.CpuTemperature or HardwareMetric.GpuTemperature => "°C",
        HardwareMetric.DisplayWidth or HardwareMetric.DisplayHeight => "px",
        _ => ""
    };
}

public sealed record RetentionPreference(int RawDays = 30, int MinuteDays = 90, int FiveMinuteDays = 365, int HourDays = 1095)
{
    public bool IsValid() => RawDays is >= 1 and <= 365 && MinuteDays > RawDays && FiveMinuteDays > MinuteDays
        && HourDays > FiveMinuteDays && HourDays <= 7300;
}

public sealed record TelemetryPreferences(ProviderPreference[] Providers, bool TrackApplications = false,
    int ProcessSeconds = 15, int ReservePercent = 10, RetentionPreference? Retention = null, Guid? ApplicationGeneration = null)
{
    public static TelemetryPreferences Default() => new(Enum.GetValues<HardwareProvider>().Select(provider =>
        new ProviderPreference(provider, true, provider switch
        {
            HardwareProvider.Cpu or HardwareProvider.Ram => 8,
            HardwareProvider.Gpu or HardwareProvider.Vram or HardwareProvider.Disk => 10,
            HardwareProvider.Sensors => 25,
            HardwareProvider.Usb => 60,
            _ => 15
        })).ToArray(), Retention: new());

    public bool IsValid() => Providers is { Length: 13 } && Providers.All(preference => preference is not null &&
        Enum.IsDefined(preference.Provider) && preference.Seconds is >= 5 and <= 300)
        && Providers.Select(preference => preference.Provider).Distinct().Count() == Providers.Length
        && ProcessSeconds is >= 10 and <= 120 && ReservePercent is >= 0 and <= 40 && (Retention is null || Retention.IsValid());

    public ProviderPreference For(HardwareProvider provider) => Array.Find(Providers, item => item.Provider == provider)
        ?? new(provider, false, 15);
}

public sealed record HardwareOverview(TelemetryPreferences Preferences, HardwareFrame[] Frames);
