using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using BatteryHistory.Contracts;

namespace BatteryHistory.Windows;

public static partial class WindowsDisplayProvider
{
    public static unsafe HardwareFrame Read(DateTimeOffset utc)
    {
        const uint activePaths = 2;
        var flags = Environment.OSVersion.Version.Build >= 22000 ? activePaths | 0x40u : activePaths;
        uint pathCount, modeCount;
        PathInfo[] paths;
        ModeInfo[] modes;
        if (GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount) != 0 || pathCount > 128 || modeCount > 512)
            return Unavailable(utc);
        paths = new PathInfo[pathCount];
        modes = new ModeInfo[modeCount];
        fixed (PathInfo* path = paths)
        fixed (ModeInfo* mode = modes)
        {
            if (QueryDisplayConfig(flags, ref pathCount, path, ref modeCount, mode, 0) != 0)
                return Unavailable(utc);
        }

        var brightness = ReadBrightness();
        var values = new List<HardwareValue> { new(HardwareMetric.DisplayCount, "", pathCount) };
        for (var index = 0; index < pathCount; index++)
        {
            var path = paths[index];
            var target = path.Target;
            var name = new TargetName
            {
                Header = Header(2, Marshal.SizeOf<TargetName>(), target.Adapter, target.Id),
                FriendlyName = "", DevicePath = ""
            };
            var named = DisplayTargetName(ref name) == 0;
            var identity = named && name.DevicePath.Length > 0 ? NormalizeMonitor(name.DevicePath)
                : target.Adapter.StableKey + "/" + target.Id.ToString(CultureInfo.InvariantCulture);
            var device = BatteryNormalization.HashId("display", identity)[..12];
            var label = named && WindowsManagement.Text(name.FriendlyName) is { } friendly ? friendly
                : "Display " + (index + 1).ToString(CultureInfo.InvariantCulture);
            values.Add(new(HardwareMetric.DisplayName, device, null, label));
            values.Add(new(HardwareMetric.DisplayInternal, device, target.Technology is 6 or 11 or 13 or 0x80000000 ? 1 : 0));
            if (target.Rate.Denominator > 0 && target.Rate.Numerator > 0)
                values.Add(new(HardwareMetric.DisplayRefresh, device, (double)target.Rate.Numerator / target.Rate.Denominator));
            if ((flags & 0x40) != 0)
                values.Add(new(HardwareMetric.DisplayDynamicRefresh, device, (path.Flags & 0x10) != 0 ? 1 : 0));
            if (path.Source.Mode < modeCount && modes[path.Source.Mode] is { Type: 1 } mode)
            {
                values.Add(new(HardwareMetric.DisplayWidth, device, mode.Width));
                values.Add(new(HardwareMetric.DisplayHeight, device, mode.Height));
                var monitor = MonitorFromPoint(new Point { X = mode.X + (int)mode.Width / 2, Y = mode.Y + (int)mode.Height / 2 }, 0);
                if (monitor != 0 && GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 && dpi >= 48)
                    values.Add(new(HardwareMetric.DisplayScale, device, 100d * dpi / 96, Confidence: ReadingConfidence.Calculated));
            }
            var hdr = new AdvancedColor
            {
                Header = Header(9, Marshal.SizeOf<AdvancedColor>(), target.Adapter, target.Id)
            };
            if (DisplayAdvancedColor(ref hdr) == 0 && (hdr.Flags & 1) != 0)
                values.Add(new(HardwareMetric.DisplayHdr, device, (hdr.Flags & 2) != 0 ? 1 : 0));
            if (brightness.TryGetValue(identity, out var level))
                values.Add(new(HardwareMetric.DisplayBrightness, device, level));
        }
        var representative = values.FirstOrDefault(value => value.Metric == HardwareMetric.DisplayInternal && value.Number == 1)?.Device
            ?? values.FirstOrDefault(value => value.Metric == HardwareMetric.DisplayName)?.Device;
        if (representative is not null)
            values.AddRange(values.Where(value => value.Device == representative &&
                value.Metric is HardwareMetric.DisplayBrightness or HardwareMetric.DisplayRefresh)
                .Select(value => value with { Device = "" }).ToArray());
        return new(HardwareProvider.Display, utc, ProviderAvailability.Available, [.. values], "Windows DisplayConfig/WMI");
    }

    private static Dictionary<string, double> ReadBrightness()
    {
        var result = new Dictionary<string, double>(StringComparer.Ordinal);
        try
        {
            foreach (var row in WindowsManagement.Read(@"root\wmi",
                "SELECT InstanceName,CurrentBrightness FROM WmiMonitorBrightness WHERE Active=True", 64))
            {
                if (row["InstanceName"] is string name && WindowsManagement.Number(row["CurrentBrightness"]) is >= 0 and <= 100 and double value)
                    result.TryAdd(NormalizeMonitor(name), value);
            }
        }
        catch (Exception exception) when (exception is ManagementException or UnauthorizedAccessException or COMException) { }
        return result;
    }

    internal static string NormalizeMonitor(string identity)
    {
        var name = identity.Trim().Replace('#', '\\').ToUpperInvariant();
        if (name.StartsWith(@"\\?\", StringComparison.Ordinal))
            name = name[4..];
        var category = name.IndexOf("\\{", StringComparison.Ordinal);
        if (category >= 0)
            name = name[..category];
        var suffix = name.LastIndexOf('_');
        if (suffix >= 0 && int.TryParse(name.AsSpan(suffix + 1), CultureInfo.InvariantCulture, out _))
            name = name[..suffix];
        return name;
    }

    private static HardwareFrame Unavailable(DateTimeOffset utc) =>
        new(HardwareProvider.Display, utc, ProviderAvailability.Unavailable, [], "Windows DisplayConfig");

    private static DeviceInfoHeader Header(uint type, int size, Luid adapter, uint target) =>
        new() { Type = type, Size = (uint)size, Adapter = adapter, Id = target };

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint Low;
        public int High;
        public readonly string StableKey => $"{High:x8}{Low:x8}";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Source
    {
        public Luid Adapter;
        public uint Id, Mode, Status;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Target
    {
        public Luid Adapter;
        public uint Id, Mode, Technology, Rotation, Scaling;
        public Rational Rate;
        public uint Scanline, Available, Status;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rational { public uint Numerator, Denominator; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo { public Source Source; public Target Target; public uint Flags; }
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct ModeInfo
    {
        public uint Type, Id;
        public Luid Adapter;
        public uint Width, Height, PixelFormat;
        public int X, Y;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoHeader { public uint Type, Size; public Luid Adapter; public uint Id; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public DeviceInfoHeader Header;
        public uint Flags, Technology;
        public ushort Manufacturer, Product;
        public uint Connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct AdvancedColor
    {
        public DeviceInfoHeader Header;
        public uint Flags, Encoding, BitDepth;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [LibraryImport("user32")]
    private static partial int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [LibraryImport("user32")]
    private static unsafe partial int QueryDisplayConfig(uint flags, ref uint numPaths, PathInfo* paths, ref uint numModes,
        ModeInfo* modes, nint topology);
    [DllImport("user32", EntryPoint = "DisplayConfigGetDeviceInfo", ExactSpelling = true)]
    private static extern int DisplayTargetName(ref TargetName name);
    [LibraryImport("user32", EntryPoint = "DisplayConfigGetDeviceInfo")]
    private static partial int DisplayAdvancedColor(ref AdvancedColor color);
    [LibraryImport("user32")]
    private static partial nint MonitorFromPoint(Point point, uint flags);
    [LibraryImport("shcore")]
    private static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
}
