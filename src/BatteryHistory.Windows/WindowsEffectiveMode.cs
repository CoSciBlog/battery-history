using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

internal sealed partial class WindowsEffectiveMode : IDisposable
{
    private readonly ModeCallback _callback;
    private readonly nint _handle;
    private int _mode = -1;

    internal WindowsEffectiveMode()
    {
        _callback = (mode, _) => Volatile.Write(ref _mode, mode);
        if (PowerRegister(1, _callback, 0, out _handle) < 0)
            _handle = 0;
    }

    internal int? Mode => Volatile.Read(ref _mode) is >= 0 and <= 6 and int mode ? mode : null;

    public void Dispose()
    {
        if (_handle != 0)
            _ = PowerUnregister(_handle);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ModeCallback(int mode, nint context);
    [DllImport("powrprof", EntryPoint = "PowerRegisterForEffectivePowerModeNotifications", ExactSpelling = true)]
    private static extern int PowerRegister(uint version, ModeCallback callback, nint context, out nint handle);
    [LibraryImport("powrprof", EntryPoint = "PowerUnregisterFromEffectivePowerModeNotifications")]
    private static partial int PowerUnregister(nint handle);
}
