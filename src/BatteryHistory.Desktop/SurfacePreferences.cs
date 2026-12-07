using BatteryHistory.Application;

namespace BatteryHistory.Desktop;

public enum SurfaceProfile { Compact, Standard, Detailed, Custom }
public enum SurfaceAnchor { TopLeft, TopRight, BottomLeft, BottomRight }
public enum SurfaceField
{
    Percent, Icon, Capacity, Power, AveragePower, RunTime, ChargeTime, Health, SessionDuration, DischargedEnergy,
    LevelChart, PowerChart, Cpu, Gpu, CpuTemperature, GpuTemperature, Ram, Vram, Fps, FrameTime, FpsPerWatt
}

public sealed record SurfacePreferences
{
    public bool StartVisible { get; init; }
    public bool HideWhenOffline { get; init; }
    public bool AlwaysOnTop { get; init; }
    public bool ClickThrough { get; init; }
    public int Opacity { get; init; } = 100;
    public int FontSize { get; init; } = 14;
    public int Width { get; init; } = 330;
    public int Height { get; init; } = 335;
    public int Seconds { get; init; } = 5;
    public AppTheme Theme { get; init; }
    public SurfaceProfile Profile { get; init; } = SurfaceProfile.Standard;
    public SurfaceAnchor Anchor { get; init; } = SurfaceAnchor.TopRight;
    public ulong Monitor { get; init; }
    public int? X { get; init; }
    public int? Y { get; init; }
    public string Accent { get; init; } = "#168977";
    public SurfaceField[] CustomFields { get; init; } = [SurfaceField.Icon, SurfaceField.Percent, SurfaceField.Power];
    public int Hotkey { get; init; }

    public static SurfacePreferences OverlayDefaults() => new()
    {
        AlwaysOnTop = true, ClickThrough = true, Width = 260, Height = 225, Opacity = 90, Seconds = 3
    };

    public bool IsValid() => Enum.IsDefined(Theme) && Enum.IsDefined(Profile) && Enum.IsDefined(Anchor) &&
        Opacity is >= 35 and <= 100 && FontSize is >= 11 and <= 30 && Width is >= 180 and <= 950 &&
        Height is >= 100 and <= 950 && Seconds is >= 2 and <= 120 && Hotkey is 0 or 8 or 9 or 10 &&
        (X is null && Y is null || X is >= -100_000 and <= 100_000 && Y is >= -100_000 and <= 100_000) &&
        DesktopPreferences.IsColor(Accent) && CustomFields is { Length: > 0 and <= 21 } &&
        CustomFields.All(Enum.IsDefined) && CustomFields.Distinct().Count() == CustomFields.Length;

    public SurfaceField[] Fields(bool overlay) => (overlay, Profile) switch
    {
        (_, SurfaceProfile.Custom) => CustomFields,
        (_, SurfaceProfile.Compact) => [SurfaceField.Icon, SurfaceField.Percent, SurfaceField.Power, SurfaceField.RunTime],
        (true, SurfaceProfile.Standard) => [SurfaceField.Percent, SurfaceField.Power, SurfaceField.RunTime, SurfaceField.Cpu,
            SurfaceField.Gpu, SurfaceField.Fps],
        (true, _) => [SurfaceField.Icon, SurfaceField.Percent, SurfaceField.Capacity, SurfaceField.Power,
            SurfaceField.AveragePower, SurfaceField.RunTime, SurfaceField.Cpu, SurfaceField.Gpu, SurfaceField.CpuTemperature,
            SurfaceField.GpuTemperature, SurfaceField.Ram, SurfaceField.Vram, SurfaceField.Fps, SurfaceField.FrameTime,
            SurfaceField.FpsPerWatt],
        (false, SurfaceProfile.Standard) => [SurfaceField.Icon, SurfaceField.Percent, SurfaceField.Capacity, SurfaceField.Power,
            SurfaceField.RunTime, SurfaceField.Health, SurfaceField.LevelChart],
        _ => [SurfaceField.Icon, SurfaceField.Percent, SurfaceField.Capacity, SurfaceField.Power, SurfaceField.AveragePower,
            SurfaceField.RunTime, SurfaceField.ChargeTime, SurfaceField.Health, SurfaceField.SessionDuration,
            SurfaceField.DischargedEnergy, SurfaceField.Cpu, SurfaceField.Gpu, SurfaceField.LevelChart, SurfaceField.PowerChart]
    };
}
