using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace BatteryHistory.Windows;

public sealed record WindowDisplay(ulong Id, ScreenRectangle Bounds, ScreenRectangle Work, bool Primary);

public static partial class WindowDisplays
{
    public static WindowDisplay[] All()
    {
        var displays = new List<WindowDisplay>();
        if (!EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
            {
                if (Read(monitor) is { } display)
                    displays.Add(display);
                return true;
            }, 0))
            return [];
        return displays.OrderByDescending(display => display.Primary).ThenBy(display => display.Bounds.Left)
            .ThenBy(display => display.Bounds.Top).ToArray();
    }

    public static WindowDisplay? FromWindow(nint window) => Read(MonitorFromWindow(window, 0));

    private static unsafe WindowDisplay? Read(nint monitor)
    {
        if (monitor == 0)
            return null;
        var info = new MonitorInfo { Size = (uint)sizeof(MonitorInfo) };
        if (!GetMonitorInfo(monitor, ref info) || info.Device[0] == '\0')
            return null;
        var name = new ReadOnlySpan<char>(info.Device, 32);
        var length = name.IndexOf('\0');
        var identifier = BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(MemoryMarshal.AsBytes(name[..(length < 0 ? 32 : length)])));
        return new(identifier, info.Bounds, info.Work, (info.Flags & 1) != 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MonitorInfo
    {
        internal uint Size;
        internal ScreenRectangle Bounds, Work;
        internal uint Flags;
        internal fixed char Device[32];
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorCallback(nint monitor, nint display, nint rectangle, nint state);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayMonitors(nint display, nint rectangle, MonitorCallback callback, nint state);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);
}
