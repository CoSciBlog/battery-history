using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using BatteryHistory.Application;
using BatteryHistory.Contracts;

namespace BatteryHistory.Windows;

public sealed partial class WindowsSystemProviders(HardwareProvider provider) : IHardwareProvider, IDisposable
{
    private long _received;
    private long _sent;
    private DateTimeOffset _previous;
    private WindowsEffectiveMode? _mode;

    public HardwareProvider Kind => provider;

    public HardwareFrame Read(DateTimeOffset utc, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return provider switch
        {
            HardwareProvider.Ram => Ram(utc),
            HardwareProvider.Wifi or HardwareProvider.Ethernet or HardwareProvider.Wwan => Network(utc),
            HardwareProvider.Power => Power(utc),
            HardwareProvider.Sensors => Sensors(utc),
            HardwareProvider.Usb => Usb(utc),
            _ => new(provider, utc, ProviderAvailability.Unavailable, [])
        };
    }

    private HardwareFrame Power(DateTimeOffset utc)
    {
        _mode ??= new();
        var frame = WindowsPowerProfile.Read(utc);
        return _mode.Mode is int mode ? frame with
        {
            Values = [.. frame.Values, new(HardwareMetric.PerformanceMode, "", mode)],
            Status = ProviderAvailability.Available
        } : frame;
    }

    public void Dispose() => _mode?.Dispose();

    private HardwareFrame Ram(DateTimeOffset utc)
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatus(ref memory) || memory.TotalPhysical == 0 || memory.AvailablePhysical > memory.TotalPhysical)
            return new(provider, utc, ProviderAvailability.Unavailable, [], "GlobalMemoryStatusEx");
        const double mib = 1024 * 1024;
        return Available(utc, "GlobalMemoryStatusEx", [
            new(HardwareMetric.RamTotal, "", memory.TotalPhysical / mib, Confidence: ReadingConfidence.Measured),
            new(HardwareMetric.RamAvailable, "", memory.AvailablePhysical / mib, Confidence: ReadingConfidence.Measured),
            new(HardwareMetric.RamUsed, "", (memory.TotalPhysical - memory.AvailablePhysical) / mib, Confidence: ReadingConfidence.Calculated),
            new(HardwareMetric.RamUsage, "", memory.Load, Confidence: ReadingConfidence.Calculated)
        ]);
    }

    private HardwareFrame Network(DateTimeOffset utc)
    {
        var devices = NetworkInterface.GetAllNetworkInterfaces().Where(device => Matches(device.NetworkInterfaceType)).ToArray();
        var values = new List<HardwareValue> { new(HardwareMetric.InterfaceCount, "", devices.Length) };
        if (devices.Length == 0)
            return Available(utc, "Win32 Network Interface", [.. values]);
        var active = devices.Where(device => device.OperationalStatus == OperationalStatus.Up).ToArray();
        var connection = active.Length > 0;
        var source = "Win32 Network Interface";
        if (provider == HardwareProvider.Wifi && WindowsWifi.Query() is { } wifi)
        {
            source += "/Native Wi-Fi";
            connection = wifi.Connected;
            if (wifi.Enabled is bool enabled)
                values.Add(new(HardwareMetric.Enabled, "", enabled ? 1 : 0));
            if (wifi.Signal is int signal)
                values.Add(new(HardwareMetric.Signal, "", signal, Confidence: ReadingConfidence.Measured));
        }
        values.Add(new(HardwareMetric.Connected, "", connection ? 1 : 0));
        long received = 0, sent = 0;
        var reads = 0;
        foreach (var device in active)
        {
            try
            {
                var stats = device.GetIPStatistics();
                received += stats.BytesReceived;
                sent += stats.BytesSent;
                reads++;
            }
            catch (NetworkInformationException) { }
        }
        var seconds = (utc - _previous).TotalSeconds;
        if (reads > 0 && seconds is > 0 and <= 330 && received >= _received && sent >= _sent)
        {
            WindowsHardwareCounters.Add(values, HardwareMetric.Received, "", (received - _received) / 1024d / seconds,
                ReadingConfidence.Calculated);
            WindowsHardwareCounters.Add(values, HardwareMetric.Sent, "", (sent - _sent) / 1024d / seconds,
                ReadingConfidence.Calculated);
        }
        _previous = reads == 0 ? default : utc;
        _received = received;
        _sent = sent;
        return Available(utc, source, [.. values]);
    }

    private bool Matches(NetworkInterfaceType type) => provider switch
    {
        HardwareProvider.Wifi => type == NetworkInterfaceType.Wireless80211,
        HardwareProvider.Wwan => type is NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2,
        _ => type is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Ethernet3Megabit or NetworkInterfaceType.FastEthernetFx
            or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.GigabitEthernet
    };

    private HardwareFrame Sensors(DateTimeOffset utc)
    {
        var rows = WindowsManagement.Read(@"root\wmi", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature", 32);
        var values = rows.Select((row, index) => (Temperature: WindowsManagement.Number(row["CurrentTemperature"]) / 10 - 273.15, index))
            .Where(item => item.Temperature is > -35 and < 150).Select(item => new HardwareValue(HardwareMetric.PlatformTemperature,
                (item.index + 1).ToString(CultureInfo.InvariantCulture), item.Temperature)).ToArray();
        return Available(utc, "ACPI/WMI", values);
    }

    private HardwareFrame Usb(DateTimeOffset utc)
    {
        var rows = WindowsManagement.Read(@"root\cimv2",
            "SELECT Service FROM Win32_PnPEntity WHERE Present=True AND PNPClass='USB'", 512);
        var counts = new List<HardwareValue> { new(HardwareMetric.UsbCount, "", rows.Length) };
        foreach (var group in rows.Select(row => WindowsManagement.Text(row["Service"])).OfType<string>()
            .GroupBy(service => service, StringComparer.OrdinalIgnoreCase))
            counts.Add(new(HardwareMetric.UsbType, group.Key, group.Count()));
        return Available(utc, "PnP/WMI", [.. counts]);
    }

    private HardwareFrame Available(DateTimeOffset utc, string source, HardwareValue[] values) =>
        new(provider, utc, values.Length == 0 ? ProviderAvailability.Unavailable : ProviderAvailability.Available, values, source);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, ExtendedVirtual;
    }

    [LibraryImport("kernel32", EntryPoint = "GlobalMemoryStatusEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatus(ref MemoryStatus status);
}
