using System.Buffers.Binary;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

public readonly record struct CpuTrayReadings(double? RatedTdpWatts, double? PackageWatts, double? EcTemperatureCelsius);

public static partial class WindowsCpuTraySensors
{
    private static readonly Guid EnergyMeterInterface = new("45bd8344-7ed6-49cf-a440-c276c933b053");
    private static readonly Lazy<double?> RatedTdp = new(ReadRatedTdp);
    private const uint GetVersion = 0x224000;
    private const uint GetMetadataSize = 0x224004;
    private const uint GetMetadata = 0x224008;
    private const uint GetMeasurement = 0x22400C;
    private const int MeasurementBytes = 16;

    public static async Task<CpuTrayReadings> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var power = await ReadPackagePowerAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return new(RatedTdp.Value, power, ReadEcTemperature());
    }

    private static double? ReadRatedTdp()
    {
        try
        {
            var processors = WindowsManagement.Read(@"root\cimv2", "SELECT Name FROM Win32_Processor", 2);
            return processors is [var processor] && WindowsManagement.Text(processor.GetValueOrDefault("Name")) is string name
                ? KnownTdp(name) : null;
        }
        catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Manufacturer default TDP for these CPU models.
    internal static double? KnownTdp(string name) =>
        MatchesModel(name, "AMD Ryzen AI 9 HX 470") || MatchesModel(name, "AMD Ryzen AI 9 HX 370") ? 28 : null;

    private static bool MatchesModel(string name, string model) =>
        name.Equals(model, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(model + " w/ ", StringComparison.OrdinalIgnoreCase);

    private static double? ReadEcTemperature()
    {
        const string counter = @"\Thermal Zone Information(*)\High Precision Temperature";
        using var counters = new PdhCounters();
        counters.Add(counter);
        counters.Collect();
        var (_, value) = counters.Read(counter)
            .FirstOrDefault(sample => sample.Instance.Equals(@"\_SB.ECTZ", StringComparison.OrdinalIgnoreCase));
        return value is >= 2232 and <= 4232 ? Math.Round(value / 10 - 273.15, 1) : null;
    }

    private static async Task<double?> ReadPackagePowerAsync(CancellationToken cancellationToken)
    {
        foreach (var path in MeterPaths())
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var meter = BatteryNative.CreateFile(path, 0x80000000, 3, 0, 3, 0, 0);
            if (meter.IsInvalid || ReadIoctl(meter, GetVersion, 2) is not { } version ||
                ReadIoctl(meter, GetMetadataSize, 4) is not { } size)
                continue;

            var bytes = BinaryPrimitives.ReadUInt32LittleEndian(size);
            if (bytes is 0 or > 65536 || ReadIoctl(meter, GetMetadata, (int)bytes) is not { } metadata ||
                PackageChannel(BinaryPrimitives.ReadUInt16LittleEndian(version), metadata) is not { } channel)
                continue;

            var length = channel.Count * MeasurementBytes;
            if (ReadIoctl(meter, GetMeasurement, length) is not { } before)
                continue;
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            if (ReadIoctl(meter, GetMeasurement, length) is { } after)
                return AverageWatts(before.AsSpan(channel.Index * MeasurementBytes, MeasurementBytes),
                    after.AsSpan(channel.Index * MeasurementBytes, MeasurementBytes));
        }
        return null;
    }

    private static byte[]? ReadIoctl(SafeFileHandle meter, uint request, int length)
    {
        var output = new byte[length];
        return BatteryNative.DeviceIoControl(meter, request, [], 0, output, (uint)length, out var returned, 0) &&
            returned == length ? output : null;
    }

    internal static (int Index, int Count)? PackageChannel(int version, ReadOnlySpan<byte> metadata)
    {
        // Offsets and packed channel lengths follow EMI_METADATA_V1 and EMI_METADATA_V2 in emi.h.
        if (version == 1 && metadata.Length >= 72)
            return IsPackage(metadata, 0, 72, BinaryPrimitives.ReadUInt16LittleEndian(metadata[70..])) ? (0, 1) : null;
        if (version != 2 || metadata.Length < 68)
            return null;

        var count = BinaryPrimitives.ReadUInt16LittleEndian(metadata[66..]);
        if (count is 0 or > 4096)
            return null;
        int? package = null;
        var offset = 68;
        for (var index = 0; index < count; index++)
        {
            if (metadata.Length - offset < 6)
                return null;
            var name = offset + 6;
            var bytes = BinaryPrimitives.ReadUInt16LittleEndian(metadata[(offset + 4)..]);
            if (bytes < 2 || bytes % 2 != 0 || bytes > metadata.Length - name)
                return null;
            if (IsPackage(metadata, offset, name, bytes))
                package ??= index;
            offset = name + bytes;
        }
        return package is int match ? (match, count) : null;
    }

    private static bool IsPackage(ReadOnlySpan<byte> metadata, int unit, int name, int bytes) =>
        bytes >= 2 && bytes % 2 == 0 && bytes <= metadata.Length - name &&
        BinaryPrimitives.ReadUInt32LittleEndian(metadata[unit..]) == 0 &&
        Encoding.Unicode.GetString(metadata.Slice(name, bytes)).TrimEnd('\0')
            .Equals("RAPL_Package0_PKG", StringComparison.OrdinalIgnoreCase);

    internal static double? AverageWatts(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
    {
        var startEnergy = BinaryPrimitives.ReadUInt64LittleEndian(before);
        var endEnergy = BinaryPrimitives.ReadUInt64LittleEndian(after);
        var startTime = BinaryPrimitives.ReadUInt64LittleEndian(before[8..]);
        var endTime = BinaryPrimitives.ReadUInt64LittleEndian(after[8..]);
        // Convert picowatt-hours over 100 ns ticks to watts.
        return endEnergy >= startEnergy && endTime > startTime && endTime - startTime <= 100_000_000
            ? (endEnergy - startEnergy) * 0.036 / (endTime - startTime)
            : null;
    }

    private static string[] MeterPaths()
    {
        if (CM_Get_Device_Interface_List_Size(out var count, in EnergyMeterInterface, 0, 0) != 0 ||
            count is <= 1 or > 65536)
            return [];
        var buffer = Marshal.AllocHGlobal((int)count * sizeof(char));
        try
        {
            return CM_Get_Device_Interface_List(in EnergyMeterInterface, 0, buffer, count, 0) == 0
                ? Marshal.PtrToStringUni(buffer, (int)count).Split('\0', StringSplitOptions.RemoveEmptyEntries)
                : [];
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [LibraryImport("cfgmgr32", EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
    private static partial uint CM_Get_Device_Interface_List_Size(out uint length, in Guid interfaceClass, nint instance, uint flags);
    [LibraryImport("cfgmgr32", EntryPoint = "CM_Get_Device_Interface_ListW")]
    private static partial uint CM_Get_Device_Interface_List(in Guid interfaceClass, nint instance, nint paths, uint length, uint flags);
}
