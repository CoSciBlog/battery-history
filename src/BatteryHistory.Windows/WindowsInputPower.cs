using System.Management;
using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public static class WindowsInputPower
{
    public static async Task<double?> ReadAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (ReadSystemMeter() is double watts)
            return watts;

        var channel = await WindowsEnergyMeter.ReadAsync(IsInputChannel, token).ConfigureAwait(false);
        return channel is > 0 and <= 1000 ? channel : null;
    }

    // EMI channel names are supplied by the driver. "System Power", CPU rails and
    // negotiated USB PD limits do not identify a measurement at the power input.
    internal static bool IsInputChannel(string name) =>
        name.Equals("AC Adapter Input Power", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("USB-C Input Power", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("System Input Power", StringComparison.OrdinalIgnoreCase);

    private static double? ReadSystemMeter()
    {
        try
        {
            var options = new System.Management.EnumerationOptions
            {
                ReturnImmediately = true, Rewindable = false, Timeout = TimeSpan.FromSeconds(2)
            };
            using var searcher = new ManagementObjectSearcher(new ManagementScope(@"root\cimv2\power"),
                new ObjectQuery("SELECT * FROM Win32_PowerMeter"), options);
            using var meters = searcher.Get();
            double? result = null;
            foreach (ManagementObject meter in meters)
            {
                using (meter)
                {
                    if (InputWatts(meter["MeterType"] as uint?, meter["SupportCapabilities"] as uint?,
                        meter["BaseUnits"] as ushort?, meter["UnitModifier"] as int?,
                        meter["CurrentReading"] as int?) is not double watts)
                        continue;

                    // Power meters can monitor just one component. Require a system association.
                    using var systems = meter.GetRelated("Win32_ComputerSystem", null, null, null, null, null, false, options);
                    using var related = systems.GetEnumerator();
                    if (!related.MoveNext())
                        continue;
                    related.Current.Dispose();
                    if (result.HasValue)
                        return null;
                    result = watts;
                }
            }
            return result;
        }
        catch (Exception error) when (error is ManagementException or COMException or UnauthorizedAccessException
            or InvalidOperationException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    internal static double? InputWatts(uint? type, uint? capabilities, ushort? units, int? modifier, int? reading)
    {
        // Win32_PowerMeter uses bit 0 for measurement and bit 8 for discharge-only.
        const ushort watts = 7;
        if (type != 0 || (capabilities & 0x101) != 1 || units != watts ||
            modifier is not (>= -9 and <= 0) || reading is not (> 0 and < int.MaxValue))
            return null;

        var power = reading.Value * Math.Pow(10, modifier.Value);
        return power <= 1000 ? power : null;
    }
}
