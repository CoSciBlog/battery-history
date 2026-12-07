using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

internal sealed partial class PdhCounters : IDisposable
{
    private const uint MoreData = 0x800007D2;
    private readonly Dictionary<string, nint> _counters = new(StringComparer.Ordinal);
    private nint _query;
    private bool _ready;

    internal void Collect()
    {
        if (_query == 0 && PdhOpenQuery(null, 0, out _query) != 0)
            return;
        _ready = PdhCollectQueryData(_query) == 0;
    }

    internal void Add(string path)
    {
        if (_query == 0 && PdhOpenQuery(null, 0, out _query) != 0)
            return;
        if (PdhAddEnglishCounter(_query, path, 0, out var counter) == 0)
            _counters.TryAdd(path, counter);
    }

    internal (string Instance, double Value)[] Read(string path)
    {
        if (!_ready || !_counters.TryGetValue(path, out var counter))
            return [];
        const uint asDouble = 0x200 | 0x8000;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, asDouble, ref size, out _, 0) != MoreData ||
            size is 0 or > 16 * 1024 * 1024)
            return [];
        var buffer = Marshal.AllocHGlobal(checked((int)size));
        try
        {
            var capacity = size;
            if (PdhGetFormattedCounterArray(counter, asDouble, ref size, out var count, buffer) != 0)
                return [];
            var stride = Marshal.SizeOf<CounterItem>();
            if (count > capacity / stride)
                return [];
            var output = new List<(string, double)>();
            for (var index = 0; index < count; index++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + checked(index * stride));
                if (item.Counter.Status <= 1 && double.IsFinite(item.Counter.Value) && Marshal.PtrToStringUni(item.Name) is { } name)
                    output.Add((name, item.Counter.Value));
            }
            return [.. output];
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (_query != 0)
            _ = PdhCloseQuery(_query);
        _query = 0;
        _counters.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public nint Name;
        public CounterValue Counter;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double Value;
    }

    [LibraryImport("pdh", EntryPoint = "PdhOpenQueryW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PdhOpenQuery(string? source, nuint data, out nint query);
    [LibraryImport("pdh", EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PdhAddEnglishCounter(nint query, string path, nuint user, out nint counter);
    [LibraryImport("pdh")]
    private static partial uint PdhCollectQueryData(nint query);
    [LibraryImport("pdh", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static partial uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, out uint count, nint items);
    [LibraryImport("pdh")]
    private static partial uint PdhCloseQuery(nint query);
}
