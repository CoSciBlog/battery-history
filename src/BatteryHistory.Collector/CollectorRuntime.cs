using System.Threading.Channels;
using BatteryHistory.Application;
using BatteryHistory.Domain;

namespace BatteryHistory.Collector;

internal sealed class CollectorRuntime
{
    internal Channel<PowerEvent> Signals { get; } = Channel.CreateBounded<PowerEvent>(
        new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    private string? _writeError;
    private Observation? _live;
    internal Observation? Live
    {
        get => Volatile.Read(ref _live);
        set => Volatile.Write(ref _live, value);
    }
    private int _fatal;
    private int _shutdown;
    internal bool SystemShutdown
    {
        get => Volatile.Read(ref _shutdown) != 0;
        set => Volatile.Write(ref _shutdown, value ? 1 : 0);
    }
    internal bool FatalError
    {
        get => Volatile.Read(ref _fatal) != 0;
        set => Volatile.Write(ref _fatal, value ? 1 : 0);
    }
    internal string? WriteError
    {
        get => Volatile.Read(ref _writeError);
        set => Volatile.Write(ref _writeError, value);
    }
}
