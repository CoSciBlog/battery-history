using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using BatteryHistory.Application;
using BatteryHistory.Domain;

namespace BatteryHistory.Windows;

internal sealed class WmiBatteryProvider(TimeProvider clock, RecordingOptions options)
{
    private Dictionary<string, Dictionary<string, object?>> _static = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, Dictionary<string, object?>> _full = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, Dictionary<string, object?>> _cycles = new(StringComparer.OrdinalIgnoreCase);
    private long? _lastMetadata;

    internal WmiReading[] Read(CancellationToken cancellationToken)
    {
        var statuses = ReadRows(@"root\wmi", "SELECT * FROM BatteryStatus", cancellationToken);
        var readings = new List<WmiReading>();
        foreach (var status in statuses)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (status.GetValueOrDefault("Active") is false || status.GetValueOrDefault("InstanceName") is not string instance)
                continue;

            if (_lastMetadata is null || clock.GetElapsedTime(_lastMetadata.Value) >= TimeSpan.FromSeconds(options.HealthSeconds) ||
                !_static.ContainsKey(instance) && clock.GetElapsedTime(_lastMetadata.Value) >= TimeSpan.FromMinutes(1))
            {
                _static = Index("BatteryStaticData", cancellationToken);
                _full = Index("BatteryFullChargedCapacity", cancellationToken);
                _cycles = Index("BatteryCycleCount", cancellationToken);
                _lastMetadata = clock.GetTimestamp();
            }

            var metadata = _static.GetValueOrDefault(instance);
            var charging = status.GetValueOrDefault("Charging") is true;
            var discharging = status.GetValueOrDefault("Discharging") is true;
            var chargeRate = Number(status, "ChargeRate");
            var dischargeRate = Number(status, "DischargeRate");
            var rate = (charging, discharging) switch
            {
                (true, false) when chargeRate <= int.MaxValue => (int?)chargeRate,
                (false, true) when dischargeRate <= int.MaxValue => -(int?)dischargeRate,
                (false, false) when chargeRate == 0 && dischargeRate == 0 => 0,
                _ => null
            };

            // With no capability flags the driver has not established that these values are absolute.
            var flags = Number(metadata, "Capabilities");
            var relative = flags is null || (flags.Value & 0x40000000) != 0;
            readings.Add(new(BatteryNormalization.Convert(new(
                BatteryNormalization.HashId("wmi", instance.ToUpperInvariant()), BatterySource.Wmi, relative,
                Number(status, "RemainingCapacity"), Number(_full.GetValueOrDefault(instance), "FullChargedCapacity"),
                Number(metadata, "DesignedCapacity"), rate, Number(status, "Voltage"),
                Number(_cycles.GetValueOrDefault(instance), "CycleCount"), null, null,
                (charging ? 4u : 0u) | (discharging ? 2u : 0u),
                metadata?.GetValueOrDefault("ManufactureName") as string,
                metadata?.GetValueOrDefault("DeviceName") as string, null)),
                NativeInstance(instance), (metadata?.GetValueOrDefault("SerialNumber") as string)?.Trim()));
        }

        return readings.Count > 0
            ? [.. readings.DistinctBy(reading => reading.Reading.Id)]
            : ReadCimBatteries(cancellationToken);
    }

    private static WmiReading[] ReadCimBatteries(CancellationToken cancellationToken) =>
        [.. ReadRows(@"root\cimv2",
            "SELECT DeviceID, Name, EstimatedChargeRemaining, EstimatedRunTime, BatteryStatus FROM Win32_Battery", cancellationToken)
            .Where(row => row.GetValueOrDefault("DeviceID") is string)
            .Select(row =>
            {
                var charge = Number(row, "BatteryStatus") switch
                {
                    1 => ChargeState.Discharging,
                    >= 6 and <= 9 => ChargeState.Charging,
                    3 => ChargeState.Idle,
                    _ => ChargeState.Unknown
                };
                var runtime = Number(row, "EstimatedRunTime");
                var percent = Number(row, "EstimatedChargeRemaining");
                return new WmiReading(new BatteryReading(BatteryNormalization.HashId("cim",
                        ((string)row["DeviceID"]!).ToUpperInvariant()), BatterySource.Wmi, DataQuality.Estimated | DataQuality.Partial,
                    null, row.GetValueOrDefault("Name") as string, null, false,
                    percent <= 100 ? percent : null, null, null, null, null, null, null, null, charge,
                    charge == ChargeState.Discharging && runtime is > 0 and < 71582788 ? runtime * 60d : null), null, null);
            }).DistinctBy(reading => reading.Reading.Id)];

    private static string NativeInstance(string instance)
    {
        var index = instance.LastIndexOf('_');
        return index > 0 && uint.TryParse(instance.AsSpan(index + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _)
            ? instance[..index] : instance;
    }

    internal sealed record WmiReading(BatteryReading Reading, string? Instance, string? Serial);

    private static Dictionary<string, Dictionary<string, object?>> Index(string type, CancellationToken token) =>
        ReadRows(@"root\wmi", "SELECT * FROM " + type, token)
            .Where(row => row.GetValueOrDefault("InstanceName") is string)
            .DistinctBy(row => (string)row["InstanceName"]!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(row => (string)row["InstanceName"]!, StringComparer.OrdinalIgnoreCase);

    internal static List<Dictionary<string, object?>> ReadRows(string scope, string query, CancellationToken token)
    {
        var rows = new List<Dictionary<string, object?>>();
        try
        {
            using var searcher = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query),
                new System.Management.EnumerationOptions { ReturnImmediately = true, Rewindable = false, Timeout = TimeSpan.FromSeconds(2) });
            using var items = searcher.Get();
            foreach (ManagementBaseObject item in items)
            {
                using (item)
                {
                    token.ThrowIfCancellationRequested();
                    rows.Add(item.Properties.Cast<PropertyData>().ToDictionary(property => property.Name,
                        property => (object?)property.Value, StringComparer.OrdinalIgnoreCase));
                }
            }
        }
        catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
        {
            // Optional Windows providers can be absent or inaccessible to the service account.
        }

        return rows;
    }

    private static uint? Number(Dictionary<string, object?>? row, string property) =>
        uint.TryParse(System.Convert.ToString(row?.GetValueOrDefault(property), CultureInfo.InvariantCulture),
            NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? BatteryNormalization.Known(value) : null;
}
