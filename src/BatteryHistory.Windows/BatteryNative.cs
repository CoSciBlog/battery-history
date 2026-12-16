using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

internal static class BatteryNative
{
    internal static readonly Guid InterfaceClass = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
    internal const uint QueryTag = 0x294040;
    internal const uint QueryInformation = 0x294044;
    internal const uint QueryStatus = 0x29404C;
    internal const int NoMoreItems = 259;
    internal const int InsufficientBuffer = 122;
    internal const int FileNotFound = 2;
    internal const int NoSuchDevice = 433;

    [StructLayout(LayoutKind.Sequential)]
    internal struct InterfaceData
    {
        internal int Size;
        internal Guid InterfaceClass;
        internal uint Flags;
        internal UIntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct DeviceInfoData
    {
        internal int Size;
        internal Guid Class;
        internal uint DeviceInstance;
        internal UIntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemPowerStatus
    {
        internal byte AcLineStatus;
        internal byte BatteryFlag;
        internal byte BatteryLifePercent;
        internal byte SystemStatusFlag;
        internal uint BatteryLifeTime;
        internal uint BatteryFullLifeTime;

        internal readonly bool BatteryAbsent => BatteryFlag != 255 && (BatteryFlag & 128) != 0;
        internal readonly int? KnownBatteryPercent => !BatteryAbsent && BatteryLifePercent <= 100 ? BatteryLifePercent : null;
    }

    internal sealed class DeviceSet : SafeHandleMinusOneIsInvalid
    {
        internal DeviceSet() : base(true) { }
        protected override bool ReleaseHandle() => SetupDiDestroyDeviceInfoList(handle);
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", ExactSpelling = true, SetLastError = true)]
    internal static extern DeviceSet SetupDiGetClassDevs(in Guid classGuid, nint enumerator, nint window, uint flags);

    [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiEnumDeviceInterfaces(DeviceSet devices, nint device, in Guid classGuid,
        uint index, ref InterfaceData interfaceData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceInterfaceDetail(DeviceSet devices, ref InterfaceData interfaceData,
        nint detail, uint detailSize, out uint required, nint deviceInfo);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceInterfaceDetail(DeviceSet devices, ref InterfaceData interfaceData,
        nint detail, uint detailSize, out uint required, ref DeviceInfoData deviceInfo);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInstanceIdW", ExactSpelling = true,
        CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceInstanceId(DeviceSet devices, ref DeviceInfoData device,
        [Out] char[] buffer, uint size, out uint required);

    [DllImport("setupapi.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(nint devices);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint security,
        uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DeviceIoControl(SafeFileHandle device, uint command,
        byte[] input, uint inputSize, [Out] byte[] output, uint outputSize, out uint returned, nint overlapped);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("powrprof.dll", ExactSpelling = true)]
    internal static extern uint CallNtPowerInformation(int level, nint input, uint inputSize,
        [Out] byte[] output, uint outputSize);
}
