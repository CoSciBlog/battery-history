using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

internal static partial class WindowsWifi
{
    internal sealed record Status(bool Connected, bool? Enabled, int? Signal);

    internal static Status? Query()
    {
        if (WlanOpenHandle(2, 0, out _, out var client) != 0)
            return null;
        try
        {
            if (WlanEnumInterfaces(client, 0, out var list) != 0 || list == 0)
                return null;
            try
            {
                var count = Marshal.ReadInt32(list);
                if (count is < 0 or > 64)
                    return null;
                var connected = false;
                var radioStates = new List<bool>();
                int? signal = null;
                // WLAN_INTERFACE_INFO is GUID, 256 WCHARs, then the 32-bit interface state.
                const int itemBytes = 16 + 512 + 4;
                for (var index = 0; index < count; index++)
                {
                    var item = list + 8 + index * itemBytes;
                    var id = Marshal.PtrToStructure<Guid>(item);
                    if (ReadRadio(client, id) is bool radio)
                        radioStates.Add(radio);
                    if (Marshal.ReadInt32(item, 16 + 512) != 1)
                        continue;
                    connected = true;
                    if (ReadRssi(client, id) is int rssi)
                        signal = Math.Max(signal ?? int.MinValue, rssi);
                }
                return new(connected, radioStates.Count == 0 ? null : radioStates.Any(value => value), signal);
            }
            finally { WlanFreeMemory(list); }
        }
        finally { _ = WlanCloseHandle(client, 0); }
    }

    private static bool? ReadRadio(nint client, Guid id)
    {
        if (WlanQueryInterface(client, in id, 4, 0, out var size, out var data, out _) != 0 || data == 0)
            return null;
        try
        {
            if (size < 4)
                return null;
            var count = Marshal.ReadInt32(data);
            if (count is <= 0 or > 64 || size < 4 + 12 * count)
                return null;
            var known = true;
            for (var index = 0; index < count; index++)
            {
                var software = Marshal.ReadInt32(data, 4 + 12 * index + 4);
                var hardware = Marshal.ReadInt32(data, 4 + 12 * index + 8);
                if (software == 1 && hardware == 1)
                    return true;
                known &= software == 2 || hardware == 2;
            }
            return known ? false : null;
        }
        finally { WlanFreeMemory(data); }
    }

    private static int? ReadRssi(nint client, Guid id)
    {
        if (WlanQueryInterface(client, in id, 0x10000102, 0, out var size, out var data, out _) != 0 || data == 0)
            return null;
        try
        {
            if (size < 4)
                return null;
            var rssi = Marshal.ReadInt32(data);
            return rssi is >= -127 and < 0 ? rssi : null;
        }
        finally { WlanFreeMemory(data); }
    }

    [LibraryImport("wlanapi")]
    private static partial uint WlanOpenHandle(uint version, nint reserved, out uint negotiated, out nint client);
    [LibraryImport("wlanapi")]
    private static partial uint WlanCloseHandle(nint client, nint reserved);
    [LibraryImport("wlanapi")]
    private static partial uint WlanEnumInterfaces(nint client, nint reserved, out nint list);
    [LibraryImport("wlanapi")]
    private static partial uint WlanQueryInterface(nint client, in Guid id, uint opcode, nint reserved, out uint size,
        out nint data, out uint kind);
    [LibraryImport("wlanapi")]
    private static partial void WlanFreeMemory(nint address);
}
