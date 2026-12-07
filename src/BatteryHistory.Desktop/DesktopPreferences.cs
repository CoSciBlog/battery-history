using System.Globalization;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.Win32;

namespace BatteryHistory.Desktop;

public enum TrayDisplay { Battery, Percent, Combined, Color, Power, Remaining, Charging }
public enum TooltipProfile { Minimal, Compact, Standard, Detailed, Custom }
public enum ChartDisplay { Line, Area, Bars }
public enum TooltipField
{
    Percent, RemainingWh, FullWh, DesignWh, PowerW, Average, Peak, RemainingTime, ChargingTime,
    Boot, Uptime, Started, Duration, StartPercent, DischargedWh, ChargedWh, Health,
    VoltageV, CurrentA, TemperatureC, Cycles, PercentChart, PowerChart, Brightness, RefreshRate, Wifi, Bluetooth,
    Wwan, PowerProfile, Cpu, Gpu, ActiveApplications
}

public sealed record DesktopPreferences
{
    public SurfacePreferences Widget { get; init; } = new();
    public SurfacePreferences Overlay { get; init; } = SurfacePreferences.OverlayDefaults();
    public NotificationRule[] Notifications { get; init; } = NotificationRule.Defaults();
    public PresentMonPreferences PresentMon { get; init; } = new();
    public AppTheme Theme { get; init; }
    public string Language { get; init; } = "";
    public bool CloseToTray { get; init; } = true;
    public bool StartHidden { get; init; }
    public bool RichTooltip { get; init; } = true;
    public TrayDisplay TrayDisplay { get; init; } = TrayDisplay.Combined;
    public ChartDisplay ChartDisplay { get; init; } = ChartDisplay.Area;
    public int WarningPercent { get; init; } = 25;
    public int CriticalPercent { get; init; } = 10;
    public string WarningColor { get; init; } = "#E7A321";
    public string CriticalColor { get; init; } = "#F05C65";
    public string NormalColor { get; init; } = "#2D9B87";
    public TooltipProfile Profile { get; init; } = TooltipProfile.Standard;
    public TooltipField[] CustomFields { get; init; } = Fields(TooltipProfile.Standard);
    public bool GroupTooltip { get; init; } = true;
    public int TooltipFont { get; init; } = 13;
    public int TooltipWidth { get; init; } = 360;
    public int TooltipHeight { get; init; } = 520;
    public int TooltipDelay { get; init; } = 350;
    public int TooltipRefresh { get; init; } = 10;
    public int TooltipMinutes { get; init; } = 30;
    public int TooltipOpacity { get; init; } = 100;

    public bool IsValid() =>
        Widget is not null && Widget.IsValid() && Overlay is not null && Overlay.IsValid() &&
        PresentMon is not null && PresentMon.IsValid() &&
        Notifications is { Length: 14 } && Notifications.All(rule => rule is not null && rule.IsValid()) &&
        Notifications.Select(rule => rule.Event).Distinct().Count() == Notifications.Length &&
        Enum.IsDefined(Theme) && Language is "" or "de-DE" or "en-US" &&
        Enum.IsDefined(TrayDisplay) && Enum.IsDefined(ChartDisplay) && Enum.IsDefined(Profile) &&
        CriticalPercent is >= 0 and <= 100 && WarningPercent >= CriticalPercent && WarningPercent <= 100 &&
        IsColor(WarningColor) && IsColor(CriticalColor) && IsColor(NormalColor) &&
        CustomFields is { Length: > 0 and <= 32 } && CustomFields.All(Enum.IsDefined) &&
        CustomFields.Distinct().Count() == CustomFields.Length && TooltipFont is >= 11 and <= 22 &&
        TooltipWidth is >= 250 and <= 550 && TooltipHeight is >= 240 and <= 850 && TooltipDelay is >= 150 and <= 1500 &&
        TooltipRefresh is >= 5 and <= 120 && TooltipMinutes is >= 5 and <= 1440 && TooltipOpacity is >= 75 and <= 100;

    public static bool IsColor(string? color) => color is { Length: 7 } && color[0] == '#' &&
        uint.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);

    public static TooltipField[] Fields(TooltipProfile profile) => profile switch
    {
        TooltipProfile.Minimal => [TooltipField.Percent, TooltipField.RemainingTime, TooltipField.ChargingTime],
        TooltipProfile.Compact => [TooltipField.Percent, TooltipField.PowerW, TooltipField.RemainingTime,
            TooltipField.ChargingTime, TooltipField.PercentChart],
        TooltipProfile.Detailed => Enum.GetValues<TooltipField>(),
        _ => [.. Enum.GetValues<TooltipField>().Where(field =>
            field is not (TooltipField.VoltageV or TooltipField.CurrentA or TooltipField.TemperatureC or TooltipField.Cycles))]
    };
}

public sealed class DesktopPreferenceStore(string file)
{
    public DesktopPreferences Load(DesktopPreferences defaults) =>
        File.Exists(file) && JsonSerializer.Deserialize<DesktopPreferences>(File.ReadAllText(file), CollectorProtocol.Json) is { } saved
            && saved.IsValid() ? saved : defaults;

    public void Save(DesktopPreferences preferences)
    {
        if (!preferences.IsValid())
            throw new ArgumentException("Invalid desktop preferences.", nameof(preferences));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var pending = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(preferences, CollectorProtocol.Json));
            File.Move(pending, file, overwrite: true);
        }
        finally
        {
            File.Delete(pending);
        }
    }
}

public sealed class DesktopAutostart(string[] arguments)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "BatteryHistory";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
    }

    public void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!enabled)
        {
            key.DeleteValue(Name, throwOnMissingValue: false);
            return;
        }
        var mode = arguments.Contains("--installed") ? " --installed" : arguments.Contains("--portable") ? " --portable" : "";
        var command = $"\"{Environment.ProcessPath}\"{mode}";
        if (command.Length > 260)
            throw new IOException("The Windows startup command exceeds the Run key limit.");
        key.SetValue(Name, command);
    }
}
