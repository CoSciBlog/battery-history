using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public sealed partial class DisplayStateNotifications : IDisposable
{
    private const uint SubclassId = 7;
    private static readonly Guid DisplayState = new("6fe69556-704a-47a0-8f24-c28d936fda47");
    private readonly nint _window;
    private readonly nint _notification;
    private readonly WindowCallback _callback;
    private readonly bool _registered;
    private readonly Action _changed;
    private int _state = -1;
    private bool _disposed;

    public DisplayStateNotifications(nint window, Action changed)
    {
        _window = window;
        _changed = changed;
        _callback = Receive;
        _registered = SetWindowSubclass(window, _callback, SubclassId, 0);
        if (_registered)
            _notification = RegisterPowerSettingNotification(window, in DisplayState, 0);
    }

    public int? On => Volatile.Read(ref _state) is >= 0 and <= 2 and int state ? state == 0 ? 0 : 1 : null;

    private nint Receive(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == 0x218 && wParam == 0x8013 && lParam != 0 &&
            Marshal.PtrToStructure<Guid>(lParam) == DisplayState && Marshal.ReadInt32(lParam, 16) == 4)
        {
            Volatile.Write(ref _state, Marshal.ReadInt32(lParam, 20));
            _changed();
        }
        else if (message is 0x7E or 0x219)
            _changed();
        return DefSubclassProc(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_notification != 0)
            _ = UnregisterPowerSettingNotification(_notification);
        if (_registered)
            _ = RemoveWindowSubclass(_window, _callback, SubclassId);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowCallback(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, WindowCallback callback, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, WindowCallback callback, nuint id);
    [LibraryImport("comctl32")]
    private static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32")]
    private static partial nint RegisterPowerSettingNotification(nint window, in Guid setting, uint flags);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterPowerSettingNotification(nint notification);
}
