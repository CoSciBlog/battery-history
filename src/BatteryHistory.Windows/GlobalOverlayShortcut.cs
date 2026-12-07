using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public sealed partial class GlobalOverlayShortcut : IDisposable
{
    private const int HotkeyId = 0x4B48;
    private const uint SubclassId = 9;
    private readonly nint _window;
    private readonly Action _invoke;
    private readonly WindowCallback _callback;
    private readonly bool _hooked;
    private bool _disposed;
    public bool Registered { get; private set; }

    public GlobalOverlayShortcut(nint window, Action invoke)
    {
        _window = window;
        _invoke = invoke;
        _callback = Receive;
        _hooked = SetWindowSubclass(window, _callback, SubclassId, 0);
    }

    public bool Configure(int functionKey)
    {
        if (Registered)
        {
            _ = UnregisterHotKey(_window, HotkeyId);
            Registered = false;
        }
        if (functionKey == 0)
            return true;
        const uint controlAltNoRepeat = 0x4003;
        return Registered = _hooked && functionKey is 8 or 9 or 10 &&
            RegisterHotKey(_window, HotkeyId, controlAltNoRepeat, (uint)(0x6f + functionKey));
    }

    private nint Receive(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint state)
    {
        if (message == 0x312 && wParam == HotkeyId && !_disposed)
        {
            _invoke();
            return 0;
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Configure(0);
        if (_hooked)
            _ = RemoveWindowSubclass(_window, _callback, SubclassId);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowCallback(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint state);
    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, WindowCallback callback, nuint id, nuint state);
    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, WindowCallback callback, nuint id);
    [LibraryImport("comctl32")]
    private static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint window, int id);
}
