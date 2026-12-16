using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public enum TrayAction { Hover, Leave, Select, Open, Menu, Restart }

public readonly record struct ScreenRectangle(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public int CenterX => Left + Width / 2;
    public int CenterY => Top + Height / 2;
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

public sealed record TrayMenuItem(uint Id, string Text, bool Enabled = true, bool Checked = false,
    IReadOnlyList<TrayMenuItem>? Submenu = null);

public sealed partial class NotificationArea : IDisposable
{
    private const uint Callback = 0x8001;
    private const uint IconId = 1;
    private readonly nint _window;
    private readonly SubclassCallback _callback;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly Action<TrayAction> _receive;
    private readonly Action<bool>? _endSession;
    private nint _icon;
    private bool _disposed;
    public bool IsRegistered { get; private set; }

    public NotificationArea(nint window, Action<TrayAction> receive, Action<bool>? endSession = null)
    {
        _window = window;
        _receive = receive;
        _endSession = endSession;
        _callback = WindowMessage;
        if (!SetWindowSubclass(window, _callback, IconId, 0))
            throw new InvalidOperationException("The window could not receive taskbar events.");
    }

    public bool Update(byte[] png, string text, bool rich)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var icon = CreateIconFromResource(png, (uint)png.Length, true, 0x00030000, 0, 0, 0);
        if (icon == 0)
            return false;
        try
        {
            var data = Data();
            data.Flags = 1 | 2 | 4 | (rich ? 0u : 0x80);
            data.Tooltip = LimitTooltip(text);
            data.CallbackMessage = Callback;
            data.Icon = icon;
            if (IsRegistered && !ShellNotifyIcon(1, ref data))
                IsRegistered = false;
            if (!IsRegistered)
            {
                if (!ShellNotifyIcon(0, ref data))
                    return false;
                data.Version = 4;
                if (!ShellNotifyIcon(4, ref data))
                {
                    ShellNotifyIcon(2, ref data);
                    return false;
                }
                IsRegistered = true;
            }

            if (_icon != 0)
                DestroyIcon(_icon);
            _icon = icon;
            icon = 0;
            return true;
        }
        finally
        {
            if (icon != 0)
                DestroyIcon(icon);
        }
    }

    public bool TryGetPlacement(out ScreenRectangle icon, out ScreenRectangle work)
    {
        var id = new IconIdentifier { Size = (uint)Marshal.SizeOf<IconIdentifier>(), Window = _window, Id = IconId };
        if (ShellNotifyIconGetRect(in id, out var rect) != 0)
        {
            var cursor = Cursor();
            rect = new() { Left = cursor.X, Right = cursor.X + 1, Top = cursor.Y, Bottom = cursor.Y + 1 };
        }
        icon = rect.ToScreenRectangle();
        var monitor = MonitorFromRect(in rect, 2);
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        var ok = monitor != 0 && GetMonitorInfo(monitor, ref info);
        work = info.Work.ToScreenRectangle();
        return ok;
    }

    public static (int X, int Y) Cursor() => GetCursorPos(out var point) ? (point.X, point.Y) : (0, 0);

    public static uint Dpi(nint window)
    {
        var result = GetDpiForWindow(window);
        return result == 0 ? 96 : result;
    }

    public static uint TaskbarDpi()
    {
        var handle = FindWindow("Shell_TrayWnd", null);
        return handle == 0 ? 96 : Dpi(handle);
    }

    public static int DoubleClickMilliseconds => checked((int)GetDoubleClickTime());

    public uint ShowMenu(IEnumerable<TrayMenuItem> entries)
    {
        var menu = CreatePopupMenu();
        if (menu == 0)
            return 0;
        try
        {
            AppendItems(menu, entries);
            var (x, y) = Cursor();
            SetForegroundWindow(_window);
            var selection = TrackPopupMenu(menu, 0x102, x, y, 0, _window, 0);
            PostMessage(_window, 0, 0, 0);
            return selection;
        }
        finally { DestroyMenu(menu); }
    }

    private static void AppendItems(nint menu, IEnumerable<TrayMenuItem> entries)
    {
        const uint separator = 0x800, popup = 0x10, disabled = 0x3, checkedItem = 0x8;
        foreach (var item in entries)
        {
            var flags = (item.Enabled ? 0u : disabled) | (item.Checked ? checkedItem : 0);
            if (item.Submenu is { Count: > 0 } children)
            {
                var submenu = CreatePopupMenu();
                if (submenu == 0)
                    continue;
                if (AppendMenu(menu, popup | flags, (nuint)submenu, item.Text))
                    AppendItems(submenu, children);
                else
                    DestroyMenu(submenu);
            }
            else
                AppendMenu(menu, item.Id == 0 ? separator : flags, item.Id, item.Text);
        }
    }

    public bool Notify(string title, string message, bool warning)
    {
        if (!IsRegistered || _disposed)
            return false;
        var data = Data();
        data.Flags = 0x10;
        data.InfoFlags = 0x80 | (warning ? 2u : 1u);
        data.InfoTitle = BoundText(title, 63);
        data.Info = BoundText(message, 255);
        return ShellNotifyIcon(1, ref data);
    }

    public static void SetPopupStyle(nint window, bool passive, int opacity)
    {
        const int Extended = -20;
        var style = GetWindowLong(window, Extended);
        style = passive ? style | 0x08000080 : (style | 0x80) & ~0x08000000;
        var layered = opacity < 100;
        style = layered ? style | 0x80000 : style & ~0x80000;
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLong(window, Extended, style) == 0 && Marshal.GetLastPInvokeError() != 0 ||
            layered && !SetLayeredWindowAttributes(window, 0, (byte)(255 * opacity / 100), 2))
            throw new InvalidOperationException("The notification popup style could not be applied.");
    }

    public static void PlacePopup(nint window, int x, int y, int width, int height) =>
        SetWindowPos(window, new(-1), x, y, width, height, 0x0010);

    public static void ShowStartupError(string title, string message) => MessageBox(0, message, title, 0x10);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint window, string text, string title, uint style);

    public static ScreenRectangle WindowBounds(nint window) =>
        GetWindowRect(window, out var bounds) ? bounds.ToScreenRectangle() : default;

    private nint WindowMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint unused)
    {
        const uint EndSession = 0x0016;
        const long EndSessionCloseApp = 0x00000001;
        const long EndSessionLogoff = 0x80000000;
        if (message == EndSession && wParam != 0)
            _endSession?.Invoke(((long)lParam & (EndSessionCloseApp | EndSessionLogoff)) == 0);

        if (message == _taskbarCreated && message != 0)
        {
            IsRegistered = false;
            _receive(TrayAction.Restart);
        }
        else if (message == Callback)
        {
            var action = ((long)lParam & 0xFFFF) switch
            {
                0x406 => TrayAction.Hover, 0x407 => TrayAction.Leave,
                0x400 or 0x401 => TrayAction.Select, 0x203 => TrayAction.Open,
                0x7B => TrayAction.Menu, _ => (TrayAction?)null
            };
            if (action.HasValue)
                _receive(action.Value);
            return 0;
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private NotifyData Data() => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyData>(), Window = _window, Id = IconId, Tooltip = "", Info = "", InfoTitle = ""
    };

    private static string LimitTooltip(string text) => BoundText(text, 127);

    private static string BoundText(string text, int limit) => text.Length <= limit ? text
        : text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        var data = Data();
        if (IsRegistered)
            ShellNotifyIcon(2, ref data);
        RemoveWindowSubclass(_window, _callback, IconId);
        if (_icon != 0)
            DestroyIcon(_icon);
        IsRegistered = false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, CallbackMessage;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tooltip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid GuidItem;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconIdentifier { public uint Size; public nint Window; public uint Id; public Guid Guid; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly ScreenRectangle ToScreenRectangle() => new(Left, Top, Right, Bottom);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public uint Size; public Rect Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassCallback(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassCallback callback, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassCallback callback, nuint id);
    [LibraryImport("comctl32")]
    private static partial nint DefSubclassProc(nint hwnd, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string message);
    [DllImport("shell32", EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyData data);
    [LibraryImport("shell32", EntryPoint = "Shell_NotifyIconGetRect")]
    private static partial int ShellNotifyIconGetRect(in IconIdentifier id, out Rect rect);
    [LibraryImport("user32", EntryPoint = "CreateIconFromResourceEx")]
    private static partial nint CreateIconFromResource(byte[] bytes, uint size, [MarshalAs(UnmanagedType.Bool)] bool icon,
        uint version, int width, int height, uint flags);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);
    [LibraryImport("user32")]
    private static partial nint MonitorFromRect(in Rect rect, uint flags);
    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [LibraryImport("user32")]
    private static partial uint GetDpiForWindow(nint hwnd);
    [LibraryImport("user32", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? windowName);
    [LibraryImport("user32")]
    private static partial uint GetDoubleClickTime();
    [LibraryImport("user32")]
    private static partial nint CreatePopupMenu();
    [LibraryImport("user32", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(nint menu, uint flags, nuint id, string text);
    [LibraryImport("user32")]
    private static partial uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rect);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);
    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint hwnd, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(nint hwnd, int index);
    [LibraryImport("user32", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(nint hwnd, int index, int style);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out Rect rect);
}
