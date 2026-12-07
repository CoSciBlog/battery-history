using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public sealed partial class ForegroundActivity : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<int, double> _durations = [];
    private readonly EventCallback _callback;
    private nint _hook;
    private long _since;
    private int _pid;

    public ForegroundActivity() => _callback = Changed;

    public bool Start()
    {
        if (_hook != 0)
            return true;
        const uint foreground = 3;
        _hook = SetWinEventHook(foreground, foreground, 0, _callback, 0, 0, 0);
        if (_hook == 0)
            return false;
        lock (_gate)
        {
            _since = Stopwatch.GetTimestamp();
            _pid = Pid(GetForegroundWindow());
        }
        return true;
    }

    public Dictionary<int, double> Take()
    {
        lock (_gate)
        {
            Accrue();
            var elapsed = new Dictionary<int, double>(_durations);
            _durations.Clear();
            return elapsed;
        }
    }

    private void Changed(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time)
    {
        lock (_gate)
        {
            Accrue();
            _pid = Pid(window);
        }
    }

    private void Accrue()
    {
        var now = Stopwatch.GetTimestamp();
        if (_pid > 0 && _since > 0 && _durations.Count < 4096)
            _durations[_pid] = _durations.GetValueOrDefault(_pid) + Stopwatch.GetElapsedTime(_since, now).TotalSeconds;
        _since = now;
    }

    private static int Pid(nint window) => window != 0 && GetWindowThreadProcessId(window, out var pid) != 0 &&
        pid <= int.MaxValue ? (int)pid : 0;

    public void Dispose()
    {
        if (_hook != 0)
            _ = UnhookWinEvent(_hook);
        _hook = 0;
        lock (_gate)
        {
            _since = 0;
            _pid = 0;
            _durations.Clear();
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void EventCallback(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time);
    [DllImport("user32", ExactSpelling = true)]
    private static extern nint SetWinEventHook(uint minimum, uint maximum, nint module, EventCallback callback,
        uint process, uint thread, uint flags);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);
    [LibraryImport("user32")]
    private static partial nint GetForegroundWindow();
    [LibraryImport("user32")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint pid);
}
