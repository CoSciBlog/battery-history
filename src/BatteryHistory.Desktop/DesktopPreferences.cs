using System.Globalization;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.Win32;

namespace BatteryHistory.Desktop;

public enum TrayDisplay { Battery, Percent, Combined, Color, Power, Remaining, Charging }
public enum ChartDisplay { Line, Area, Bars }
public sealed record DesktopPreferences
{
    public NotificationRule[] Notifications { get; init; } = NotificationRule.Defaults();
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
    public int TooltipDelay { get; init; } = 350;
    public double CpuTdpWatts { get; init; }

    public bool IsValid() =>
        Notifications is { Length: 14 } && Notifications.All(rule => rule is not null && rule.IsValid()) &&
        Notifications.Select(rule => rule.Event).Distinct().Count() == Notifications.Length &&
        Enum.IsDefined(Theme) && Language is "" or "de-DE" or "en-US" &&
        Enum.IsDefined(TrayDisplay) && Enum.IsDefined(ChartDisplay) &&
        CriticalPercent is >= 0 and <= 100 && WarningPercent >= CriticalPercent && WarningPercent <= 100 &&
        IsColor(WarningColor) && IsColor(CriticalColor) && IsColor(NormalColor) &&
        TooltipDelay is >= 150 and <= 1500 && CpuTdpWatts is >= 0 and <= 1000;

    public static bool IsColor(string? color) => color is { Length: 7 } && color[0] == '#' &&
        uint.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);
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

public sealed class DesktopAutostart(bool installed)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "BatteryHistory";

    public bool Available => installed;

    public bool Enabled
    {
        get
        {
            if (!Available)
                return false;
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string command && string.Equals(command, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void Set(bool enabled)
    {
        if (!Available)
            return;
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!enabled)
        {
            key.DeleteValue(Name, throwOnMissingValue: false);
            return;
        }
        var command = Command;
        if (command.Length > 260)
            throw new IOException("The Windows startup command exceeds the Run key limit.");
        key.SetValue(Name, command);
    }

    private static string Command => $"\"{Environment.ProcessPath}\" --installed --background";
}
