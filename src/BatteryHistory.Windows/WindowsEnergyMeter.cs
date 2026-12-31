using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

internal static partial class WindowsEnergyMeter
{
    private static readonly Guid EnergyMeterInterface = new("45bd8344-7ed6-49cf-a440-c276c933b053");
    private const uint GetVersion = 0x224000;
    private const uint GetMetadataSize = 0x224004;
    private const uint GetMetadata = 0x224008;
    private const uint GetMeasurement = 0x22400C;
    private const int MeasurementBytes = 16;

    internal static bool IsPackage(string name) => name.Equals("RAPL_Package0_PKG", StringComparison.OrdinalIgnoreCase);

    internal static async Task<double?> ReadAsync(Func<string, bool> matches, CancellationToken cancellationToken)
    {
        double? watts = null;
        foreach (var path in MeterPaths())
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var meter = BatteryNative.CreateFile(path, 0x80000000, 3, 0, 3, 0, 0);
            if (meter.IsInvalid || ReadIoctl(meter, GetVersion, 2) is not { } version ||
                ReadIoctl(meter, GetMetadataSize, 4) is not { } size)
                continue;

            var bytes = BinaryPrimitives.ReadUInt32LittleEndian(size);
            if (bytes is 0 or > 65536 || ReadIoctl(meter, GetMetadata, (int)bytes) is not { } metadata ||
                FindChannel(BinaryPrimitives.ReadUInt16LittleEndian(version), metadata, matches) is not { } channel)
                continue;

            if (watts.HasValue || channel.Index < 0)
                return null;
            var length = channel.Count * MeasurementBytes;
            if (ReadIoctl(meter, GetMeasurement, length) is not { } before)
                continue;
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            if (ReadIoctl(meter, GetMeasurement, length) is { } after)
                watts = AverageWatts(before.AsSpan(channel.Index * MeasurementBytes, MeasurementBytes),
                    after.AsSpan(channel.Index * MeasurementBytes, MeasurementBytes));
        }
        return watts;
    }

    private static byte[]? ReadIoctl(SafeFileHandle meter, uint request, int length)
    {
        var output = new byte[length];
        return BatteryNative.DeviceIoControl(meter, request, [], 0, output, (uint)length, out var returned, 0) &&
            returned == length ? output : null;
    }

    internal static (int Index, int Count)? FindChannel(int version, ReadOnlySpan<byte> metadata, Func<string, bool> matches)
    {
        // Offsets and packed channel lengths follow EMI_METADATA_V1 and EMI_METADATA_V2 in emi.h.
        if (version == 1 && metadata.Length >= 72)
            return Matches(metadata, 0, 72, BinaryPrimitives.ReadUInt16LittleEndian(metadata[70..]), matches) ? (0, 1) : null;
        if (version != 2 || metadata.Length < 68)
            return null;

        var count = BinaryPrimitives.ReadUInt16LittleEndian(metadata[66..]);
        if (count is 0 or > 4096)
            return null;
        int? found = null;
        var offset = 68;
        for (var index = 0; index < count; index++)
        {
            if (metadata.Length - offset < 6)
                return null;
            var name = offset + 6;
            var bytes = BinaryPrimitives.ReadUInt16LittleEndian(metadata[(offset + 4)..]);
            if (bytes < 2 || bytes % 2 != 0 || bytes > metadata.Length - name)
                return null;
            if (Matches(metadata, offset, name, bytes, matches))
            {
                if (found.HasValue)
                    return (-1, count); // Ambiguous channels must not be added together.
                found = index;
            }
            offset = name + bytes;
        }
        return found is int match ? (match, count) : null;
    }

    private static bool Matches(ReadOnlySpan<byte> metadata, int unit, int name, int bytes, Func<string, bool> matches) =>
        bytes >= 2 && bytes % 2 == 0 && bytes <= metadata.Length - name &&
        BinaryPrimitives.ReadUInt32LittleEndian(metadata[unit..]) == 0 &&
        matches(Encoding.Unicode.GetString(metadata.Slice(name, bytes)).TrimEnd('\0'));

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
