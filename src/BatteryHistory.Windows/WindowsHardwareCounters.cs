using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using BatteryHistory.Application;
using BatteryHistory.Contracts;

namespace BatteryHistory.Windows;

public sealed class WindowsHardwareCounters(HardwareProvider provider) : IHardwareProvider, IDisposable
{
    private const string CpuUsage = @"\Processor Information(*)\% Processor Time";
    private const string CpuFrequency = @"\Processor Information(*)\Processor Frequency";
    private const string CpuIdle = @"\Processor(*)\% Processor Time";
    internal const string GpuUsage = @"\GPU Engine(*)\Utilization Percentage";
    private const string Dedicated = @"\GPU Adapter Memory(*)\Dedicated Usage";
    private const string Shared = @"\GPU Adapter Memory(*)\Shared Usage";
    private const string Committed = @"\GPU Adapter Memory(*)\Total Committed";
    private const string DiskRead = @"\PhysicalDisk(*)\Disk Read Bytes/sec";
    private const string DiskWrite = @"\PhysicalDisk(*)\Disk Write Bytes/sec";
    private const string DiskIdle = @"\PhysicalDisk(*)\% Idle Time";

    private PdhCounters? _counters;
    private HardwareValue[] _inventory = [];
    private DateTimeOffset _inventoryAt;

    public HardwareProvider Kind => provider;

    public HardwareFrame Read(DateTimeOffset utc, CancellationToken token)
    {
        if (_counters is null)
        {
            _counters = new();
            foreach (var counter in Paths(provider))
                _counters.Add(counter);
        }
        _counters.Collect();
        token.ThrowIfCancellationRequested();
        var values = new List<HardwareValue>();
        var status = provider switch
        {
            HardwareProvider.Cpu => Cpu(values),
            HardwareProvider.Gpu => Gpu(values),
            HardwareProvider.Vram => Memory(values),
            HardwareProvider.Disk => Disk(values),
            _ => false
        };
        if (provider is HardwareProvider.Cpu or HardwareProvider.Gpu && utc - _inventoryAt > TimeSpan.FromMinutes(15))
        {
            _inventoryAt = utc;
            _inventory = QueryInventory(provider);
        }
        values.AddRange(_inventory);
        return new(provider, utc, status || _inventory.Length != 0 ? ProviderAvailability.Available : ProviderAvailability.Unavailable,
            [.. values], "PDH/WMI");
    }

    private bool Cpu(List<HardwareValue> values)
    {
        var load = _counters!.Read(CpuUsage);
        if (load.Length == 0)
            load = _counters.Read(CpuIdle);
        foreach (var (name, value) in load.Take(260))
        {
            if (name.EndsWith(",_Total", StringComparison.OrdinalIgnoreCase))
                continue;
            var aggregate = IsTotal(name);
            Add(values, aggregate ? HardwareMetric.CpuUsage : HardwareMetric.CpuCoreUsage, aggregate ? "" : name,
                Math.Clamp(value, 0, 100));
        }
        var clocks = _counters.Read(CpuFrequency).Where(row => !row.Instance.EndsWith("_Total", StringComparison.OrdinalIgnoreCase)
            && row.Value > 0).Take(256).ToArray();
        foreach (var (instance, clock) in clocks)
            Add(values, HardwareMetric.CpuClock, instance, clock, ReadingConfidence.Reported);
        if (clocks.Length > 0)
            Add(values, HardwareMetric.CpuAverageClock, "", clocks.Average(row => row.Value), ReadingConfidence.Calculated);
        return load.Length > 0 || clocks.Length > 0;
    }

    private bool Gpu(List<HardwareValue> values)
    {
        var engines = _counters!.Read(GpuUsage).Select(row =>
            TryParseEngine(row.Instance, out var engine) ? (Engine: engine, Value: row.Value) : default)
            .Where(item => item.Engine is not null).ToArray();
        foreach (var adapter in engines.GroupBy(item => item.Engine!.Adapter, StringComparer.Ordinal).Take(16))
        {
            var utilization = adapter.GroupBy(item => (item.Engine!.Index, item.Engine.Type))
                .Select(group => (group.Key.Type, group.Key.Index, Utilization: Math.Clamp(group.Sum(item => item.Value), 0, 100)))
                .Take(64).ToArray();
            Add(values, HardwareMetric.GpuUsage, adapter.Key, utilization.Max(item => item.Utilization), ReadingConfidence.Calculated);
            Add(values, HardwareMetric.GpuActive, adapter.Key, utilization.Any(item => item.Utilization > 0) ? 1 : 0,
                ReadingConfidence.Calculated);
            foreach (var (engine, index, load) in utilization)
                Add(values, HardwareMetric.GpuEngineUsage, adapter.Key + "/" + engine + "/" + index, load, ReadingConfidence.Calculated);
        }
        if (values.Count > 0)
            Add(values, HardwareMetric.GpuUsage, "", values.Where(item => item.Metric == HardwareMetric.GpuUsage)
                .Max(item => item.Number)!.Value, ReadingConfidence.Calculated);
        return engines.Length > 0;
    }

    private bool Memory(List<HardwareValue> values)
    {
        foreach (var (counter, metric) in new[] { (Dedicated, HardwareMetric.VramUsed), (Shared, HardwareMetric.VramShared),
            (Committed, HardwareMetric.VramCommitted) })
        {
            var rows = _counters!.Read(counter).Where(row => row.Value >= 0 && row.Instance.StartsWith("luid_", StringComparison.OrdinalIgnoreCase))
                .Take(32).ToArray();
            foreach (var (name, bytes) in rows)
                Add(values, metric, AdapterId(name.Split('#', 2)[0]), bytes / (1024 * 1024));
            if (rows.Length > 0)
                Add(values, metric, "", rows.Sum(row => row.Value) / (1024 * 1024), ReadingConfidence.Calculated);
        }
        return values.Count > 0;
    }

    private bool Disk(List<HardwareValue> values)
    {
        foreach (var (name, metric) in new[] { (DiskRead, HardwareMetric.DiskRead), (DiskWrite, HardwareMetric.DiskWrite),
            (DiskIdle, HardwareMetric.DiskUsage) })
        {
            foreach (var (instance, number) in _counters!.Read(name).Take(64))
            {
                var total = IsTotal(instance);
                if (metric == HardwareMetric.DiskUsage && total)
                    continue;
                var device = total ? "" : BatteryNormalization.HashId("disk", instance)[..12];
                var value = metric == HardwareMetric.DiskUsage ? Math.Clamp(100 - number, 0, 100) : Math.Max(number, 0) / 1024;
                Add(values, metric, device, value);
            }
        }
        return values.Count > 0;
    }

    private static bool IsTotal(string name) => string.Equals(name, "_Total", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Paths(HardwareProvider provider) => provider switch
    {
        HardwareProvider.Cpu => [CpuUsage, CpuIdle, CpuFrequency],
        HardwareProvider.Gpu => [GpuUsage],
        HardwareProvider.Vram => [Dedicated, Shared, Committed],
        HardwareProvider.Disk => [DiskRead, DiskWrite, DiskIdle],
        _ => []
    };

    internal static void Add(List<HardwareValue> items, HardwareMetric metric, string device, double value,
        ReadingConfidence confidence = ReadingConfidence.Measured) => items.Add(new(metric, device, value, Confidence: confidence));

    internal static bool TryParseEngine(string value, out GpuEngine? result)
    {
        result = null;
        var parts = value.Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 11 || !parts[0].Equals("pid", StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var process) ||
            !parts[2].Equals("luid", StringComparison.OrdinalIgnoreCase) ||
            !parts[5].Equals("phys", StringComparison.OrdinalIgnoreCase) ||
            !parts[7].Equals("eng", StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(parts[8], NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            return false;
        var adapter = AdapterId(string.Join('_', parts[2..7]));
        var type = parts[10][..Math.Min(24, parts[10].Length)];
        result = new(process, adapter, index, type);
        return true;
    }

    internal static string AdapterId(string value) => BatteryNormalization.HashId("gpu", value.ToLowerInvariant())[..12];

    internal sealed record GpuEngine(int Pid, string Adapter, int Index, string Type);

    private static HardwareValue[] QueryInventory(HardwareProvider provider)
    {
        try
        {
            var cpu = provider == HardwareProvider.Cpu;
            var rows = WindowsManagement.Read(@"root\cimv2", cpu
                ? "SELECT Manufacturer,Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor"
                : "SELECT AdapterCompatibility,Name FROM Win32_VideoController", 16);
            var results = new List<HardwareValue>();
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                var key = index.ToString(CultureInfo.InvariantCulture);
                var vendor = WindowsManagement.Text(row[cpu ? "Manufacturer" : "AdapterCompatibility"]);
                var name = WindowsManagement.Text(row["Name"]);
                if (vendor is not null)
                    results.Add(new(cpu ? HardwareMetric.CpuMaker : HardwareMetric.GpuMaker, key, null, vendor));
                if (name is not null)
                    results.Add(new(cpu ? HardwareMetric.CpuModel : HardwareMetric.GpuModel, key, null, name));
                if (!cpu)
                    continue;
                if (WindowsManagement.Number(row["NumberOfCores"]) is double cores)
                    results.Add(new(HardwareMetric.CpuCores, key, cores));
                if (WindowsManagement.Number(row["NumberOfLogicalProcessors"]) is double threads)
                    results.Add(new(HardwareMetric.CpuThreads, key, threads));
            }
            return [.. results];
        }
        catch (ManagementException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
        catch (COMException) { return []; }
    }

    public void Dispose() => _counters?.Dispose();
}
