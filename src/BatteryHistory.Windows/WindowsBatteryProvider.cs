using System.Runtime.InteropServices;
using System.Text;
using BatteryHistory.Application;
using BatteryHistory.Domain;
using Microsoft.Win32.SafeHandles;
using static System.Buffers.Binary.BinaryPrimitives;

namespace BatteryHistory.Windows;

public sealed class WindowsBatteryProvider(TimeProvider clock, RecordingOptions options, bool useNative = true) : IBatteryProvider
{
    private readonly Dictionary<string, DeviceInfo> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly WmiBatteryProvider _wmi = new(clock, options);
    private readonly object _gate = new();

    public static int? ReadSystemBatteryPercent() =>
        BatteryNative.GetSystemPowerStatus(out var status) ? status.KnownBatteryPercent : null;

    public ValueTask<BatterySnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(cancellationToken));
        }
    }

    private BatterySnapshot Read(CancellationToken cancellationToken)
    {
        var systemAvailable = BatteryNative.GetSystemPowerStatus(out var system);
        var power = !systemAvailable ? PowerSource.Unknown : system.AcLineStatus switch
        { 0 => PowerSource.Battery, 1 => PowerSource.External, _ => PowerSource.Unknown };
        var absent = systemAvailable && system.BatteryAbsent;
        var percent = systemAvailable ? system.KnownBatteryPercent : null;
        var seconds = systemAvailable && power == PowerSource.Battery
            ? BatteryNormalization.Known(system.BatteryLifeTime) : null;
        if (seconds is null && power == PowerSource.Battery && !absent)
        {
            // SystemBatteryState reports an aggregate estimate. Never turn it into a physical battery.
            var systemBattery = new byte[32];
            if (BatteryNative.CallNtPowerInformation(5, 0, 0, systemBattery, (uint)systemBattery.Length) == 0 && systemBattery[1] != 0)
                seconds = BatteryNormalization.Known(ReadUInt32LittleEndian(systemBattery.AsSpan(20)));
        }

        var (interfaces, scanFailed) = useNative ? Enumerate(cancellationToken) : ([], false);
        var batteries = new List<BatteryReading>();
        var lost = scanFailed ? 1 : 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var device in interfaces.DistinctBy(device => device.Path, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reading = ReadDevice(device.Path, out var failed);
            if (reading is not null)
                batteries.Add(seen.Add(reading.Id) ? reading : reading with
                { Id = BatteryNormalization.HashId("interface", device.Path.ToUpperInvariant() + "|" + reading.Id) });
            if (failed)
                lost++;
        }

        if (!scanFailed)
            foreach (var stale in _devices.Keys.Except(interfaces.Select(device => device.Path), StringComparer.OrdinalIgnoreCase).ToArray())
                _devices.Remove(stale);

        var source = BatterySource.WindowsBattery;
        if (batteries.Count == 0 && !absent)
        {
            var known = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in interfaces)
                if (item.Instance is not null && _devices.TryGetValue(item.Path, out var previous))
                    known.TryAdd(item.Instance, previous);

            batteries.AddRange(_wmi.Read(cancellationToken).Select(fallback =>
                fallback.Instance is not null && fallback.Serial is not null &&
                known.TryGetValue(fallback.Instance, out var previous) &&
                string.Equals(previous.Serial, fallback.Serial, StringComparison.OrdinalIgnoreCase)
                    ? fallback.Reading with { Id = previous.Id } : fallback.Reading).DistinctBy(reading => reading.Id));
            source = batteries.Count == 0 ? BatterySource.SystemPowerStatus : BatterySource.Wmi;
        }

        var presence = batteries.Count > 0 || percent.HasValue ? BatteryPresence.Present
            : absent ? BatteryPresence.Absent : BatteryPresence.Unknown;
        if (power == PowerSource.Unknown && batteries.Count > 0 &&
            batteries.All(battery => battery.Charge == ChargeState.Discharging))
            power = PowerSource.Battery;

        var charge = systemAvailable && system.BatteryFlag != 255 && (system.BatteryFlag & 8) != 0
            ? ChargeState.Charging : power == PowerSource.Battery && presence == BatteryPresence.Present
            ? ChargeState.Discharging : ChargeState.Unknown;
        return new(clock.GetUtcNow(), power, presence, source,
            [.. batteries.OrderBy(battery => battery.Id, StringComparer.Ordinal)],
            BatteryMath.Aggregate(batteries, percent, lost > 0, charge), lost, seconds);
    }

    private BatteryReading? ReadDevice(string path, out bool failed)
    {
        failed = false;
        using var device = BatteryNative.CreateFile(path, 0x80000000, 3, 0, 3, 0, 0);
        if (device.IsInvalid)
        {
            failed = true;
            return null;
        }

        var tagBuffer = new byte[4];
        var statusBuffer = new byte[16];
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (!Query(device, BatteryNative.QueryTag, new byte[4], tagBuffer, 4, out _, out var tagError))
            {
                _devices.Remove(path);
                failed = tagError is not BatteryNative.FileNotFound and not BatteryNative.NoSuchDevice;
                return null;
            }

            var tag = ReadUInt32LittleEndian(tagBuffer);
            if (tag == 0)
            {
                _devices.Remove(path);
                return null;
            }

            if (!_devices.TryGetValue(path, out var info) || info.Tag != tag ||
                clock.GetElapsedTime(info.ReadAt) >= TimeSpan.FromSeconds(options.HealthSeconds))
            {
                var metadata = new byte[36];
                if (!Information(device, tag, 0, metadata, 36, out _, out var infoError))
                {
                    if (infoError is BatteryNative.FileNotFound or BatteryNative.NoSuchDevice)
                        continue;
                    failed = true;
                    return null;
                }

                var capabilities = ReadUInt32LittleEndian(metadata);
                // Track system battery packs. Exclude short-term UPS battery interfaces.
                if ((capabilities & 0x80000000) == 0 || (capabilities & 0x20000000) != 0)
                    return null;

                var unique = ReadText(device, tag, 7);
                var serial = ReadText(device, tag, 8);
                var id = BatteryNormalization.HashId(unique is null ? "slot" : "native", unique ?? path.ToUpperInvariant() + "|" + serial);
                info = new(tag, clock.GetTimestamp(), id, (capabilities & 0x40000000) != 0,
                    ReadUInt32LittleEndian(metadata.AsSpan(16)), ReadUInt32LittleEndian(metadata.AsSpan(12)),
                    ReadUInt32LittleEndian(metadata.AsSpan(32)), ReadText(device, tag, 6), ReadText(device, tag, 4),
                    Encoding.ASCII.GetString(metadata, 8, 4).Trim('\0', ' '), serial);
                _devices[path] = info;
            }

            var waitStatus = new byte[20];
            WriteUInt32LittleEndian(waitStatus, tag);
            if (!Query(device, BatteryNative.QueryStatus, waitStatus, statusBuffer, 16, out _, out var statusError))
            {
                if (statusError is BatteryNative.FileNotFound or BatteryNative.NoSuchDevice)
                    continue;
                failed = true;
                return BatteryNormalization.Convert(new(info.Id, BatterySource.WindowsBattery, info.Relative,
                    null, info.Full, info.Design, null, null, info.Cycles, null, null, null,
                    info.Manufacturer, info.Model, info.Chemistry));
            }

            return BatteryNormalization.Convert(new(info.Id, BatterySource.WindowsBattery, info.Relative,
                ReadUInt32LittleEndian(statusBuffer.AsSpan(4)), info.Full, info.Design,
                ReadInt32LittleEndian(statusBuffer.AsSpan(12)), ReadUInt32LittleEndian(statusBuffer.AsSpan(8)),
                info.Cycles, ReadNumber(device, tag, 2),
                (ReadUInt32LittleEndian(statusBuffer) & 2) != 0 ? ReadNumber(device, tag, 3) : null,
                ReadUInt32LittleEndian(statusBuffer), info.Manufacturer, info.Model, info.Chemistry));
        }

        _devices.Remove(path);
        failed = true;
        return null;
    }

    private static (List<DeviceInterface> Interfaces, bool Failed) Enumerate(CancellationToken cancellationToken)
    {
        using var devices = BatteryNative.SetupDiGetClassDevs(in BatteryNative.InterfaceClass, 0, 0, 0x12);
        var paths = new List<DeviceInterface>();
        if (devices.IsInvalid)
            return (paths, true);

        var failed = false;
        for (uint index = 0; ; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var data = new BatteryNative.InterfaceData { Size = Marshal.SizeOf<BatteryNative.InterfaceData>() };
            if (!BatteryNative.SetupDiEnumDeviceInterfaces(devices, 0, in BatteryNative.InterfaceClass, index, ref data))
                return (paths, failed || Marshal.GetLastPInvokeError() != BatteryNative.NoMoreItems);

            if (BatteryNative.SetupDiGetDeviceInterfaceDetail(devices, ref data, 0, 0, out var size, 0) ||
                Marshal.GetLastPInvokeError() != BatteryNative.InsufficientBuffer || size is < 6 or > 65536)
            {
                failed = true;
                continue;
            }

            var detail = Marshal.AllocHGlobal((int)size);
            try
            {
                Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                var device = new BatteryNative.DeviceInfoData { Size = Marshal.SizeOf<BatteryNative.DeviceInfoData>() };
                if (BatteryNative.SetupDiGetDeviceInterfaceDetail(devices, ref data, detail, size, out _, ref device))
                {
                    var path = Marshal.PtrToStringUni(detail + 4, ((int)size - 4) / 2)?.Split('\0', 2)[0];
                    if (!string.IsNullOrEmpty(path))
                    {
                        var characters = new char[256];
                        var instance = BatteryNative.SetupDiGetDeviceInstanceId(devices, ref device, characters,
                            (uint)characters.Length, out var written) && written is > 1 and <= 256
                            ? new string(characters, 0, (int)written - 1) : null;
                        paths.Add(new(path, instance));
                    }
                    else
                        failed = true;
                }
                else
                    failed = true;
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
            }
        }
    }

    private static string? ReadText(SafeFileHandle device, uint tag, int level)
    {
        var data = new byte[512];
        if (!Information(device, tag, level, data, 2, out var length, out _))
            return null;
        var value = Encoding.Unicode.GetString(data.AsSpan(0, length & ~1)).Split('\0', 2)[0].Trim();
        return value.Length > 0 ? value : null;
    }

    private static uint? ReadNumber(SafeFileHandle device, uint tag, int level)
    {
        var data = new byte[4];
        return Information(device, tag, level, data, 4, out _, out _) ? ReadUInt32LittleEndian(data) : null;
    }

    private static bool Information(SafeFileHandle device, uint tag, int level, byte[] output, int minimum,
        out int length, out int error)
    {
        var input = new byte[12];
        WriteUInt32LittleEndian(input, tag);
        WriteInt32LittleEndian(input.AsSpan(4), level);
        return Query(device, BatteryNative.QueryInformation, input, output, minimum, out length, out error);
    }

    private static bool Query(SafeFileHandle device, uint code, byte[] input, byte[] output, int minimum,
        out int length, out int error)
    {
        var success = BatteryNative.DeviceIoControl(device, code, input, (uint)input.Length, output,
            (uint)output.Length, out var returned, 0);
        error = success ? 0 : Marshal.GetLastPInvokeError();
        length = returned <= (uint)output.Length ? (int)returned : 0;
        return success && length >= minimum;
    }

    private sealed record DeviceInfo(uint Tag, long ReadAt, string Id, bool Relative, uint Full, uint Design,
        uint Cycles, string? Manufacturer, string? Model, string? Chemistry, string? Serial);

    private sealed record DeviceInterface(string Path, string? Instance);
}
