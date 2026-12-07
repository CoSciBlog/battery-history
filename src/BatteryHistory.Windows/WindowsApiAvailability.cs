using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace BatteryHistory.Windows;

[SupportedOSPlatform("windows")]
public static class WindowsApiAvailability
{
    public static bool CanEnumerateBatteryInterfaces() =>
        HasExport("setupapi.dll", "SetupDiEnumDeviceInterfaces");

    public static bool CanReadSystemPowerStatus() =>
        HasExport("kernel32.dll", "GetSystemPowerStatus");

    private static bool HasExport(string library, string export)
    {
        if (!NativeLibrary.TryLoad(library, typeof(WindowsApiAvailability).Assembly, DllImportSearchPath.System32, out var module))
        {
            return false;
        }

        try
        {
            return NativeLibrary.TryGetExport(module, export, out _);
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }
}
