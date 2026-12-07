using System.Runtime.InteropServices;
using BatteryHistory.Contracts;

namespace BatteryHistory.Windows;

internal static partial class WindowsPowerProfile
{
    private static readonly Guid Processor = new("54533251-82be-4824-96c1-47b60b740d00");
    private static readonly Guid Minimum = new("893dee8e-2bef-41e0-89c6-b55d0929964c");
    private static readonly Guid Maximum = new("bc5038f7-23e0-4960-96da-33abaf5935ec");

    internal static HardwareFrame Read(DateTimeOffset utc)
    {
        var values = new List<HardwareValue>();
        var status = BatteryNative.GetSystemPowerStatus(out var power);
        if (status)
        {
            if (power.AcLineStatus <= 1)
                values.Add(new(HardwareMetric.PowerSource, "", power.AcLineStatus));
            if (power.SystemStatusFlag <= 1)
                values.Add(new(HardwareMetric.EnergySaver, "", power.SystemStatusFlag));
        }
        if (PowerGetActiveScheme(0, out var active) == 0 && active != 0)
        {
            try
            {
                var scheme = Marshal.PtrToStructure<Guid>(active);
                values.Add(new(HardwareMetric.PowerScheme, "", null, Name(scheme)));
                var schemes = Schemes();
                if (schemes.Length > 0)
                    values.Add(new(HardwareMetric.PowerSchemes, "", null, schemes));
                ReadLimit(values, scheme, Minimum, HardwareMetric.CpuMinimum);
                ReadLimit(values, scheme, Maximum, HardwareMetric.CpuMaximum);
            }
            finally { _ = LocalFree(active); }
        }
        return new(HardwareProvider.Power, utc, values.Count > 0 ? ProviderAvailability.Available : ProviderAvailability.Unavailable,
            [.. values], "Windows Power Policy");
    }

    private static void ReadLimit(List<HardwareValue> values, Guid scheme, Guid setting, HardwareMetric metric)
    {
        if (PowerReadACValueIndex(0, in scheme, in Processor, in setting, out var ac) == 0 && ac <= 100)
            values.Add(new(metric, "AC", ac, Confidence: ReadingConfidence.Configured));
        if (PowerReadDCValueIndex(0, in scheme, in Processor, in setting, out var dc) == 0 && dc <= 100)
            values.Add(new(metric, "DC", dc, Confidence: ReadingConfidence.Configured));
    }

    private static string Schemes()
    {
        var names = new List<string>();
        for (uint index = 0; index < 32; index++)
        {
            uint length = 16;
            if (PowerEnumerate(0, 0, 0, 16, index, out var scheme, ref length) != 0 || length != 16)
                break;
            names.Add(Name(scheme));
        }
        var combined = string.Join(" · ", names);
        return combined[..Math.Min(combined.Length, 900)];
    }

    private static string Name(Guid scheme)
    {
        uint length = 0;
        var sizing = PowerReadFriendlyName(0, in scheme, 0, 0, 0, ref length);
        if (sizing is not (0 or 234) || length is < 2 or > 4096)
            return scheme.ToString("D");
        var buffer = Marshal.AllocHGlobal((int)length);
        try
        {
            return PowerReadFriendlyName(0, in scheme, 0, 0, buffer, ref length) == 0 &&
                WindowsManagement.Text(Marshal.PtrToStringUni(buffer, (int)length / 2).TrimEnd('\0')) is { } name
                ? name : scheme.ToString("D");
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [LibraryImport("powrprof")]
    private static partial uint PowerGetActiveScheme(nint root, out nint scheme);
    [LibraryImport("powrprof")]
    private static partial uint PowerEnumerate(nint root, nint scheme, nint subgroup, uint access, uint index,
        out Guid buffer, ref uint size);
    [LibraryImport("powrprof")]
    private static partial uint PowerReadFriendlyName(nint root, in Guid scheme, nint subgroup, nint setting, nint buffer, ref uint size);
    [LibraryImport("powrprof")]
    private static partial uint PowerReadACValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);
    [LibraryImport("powrprof")]
    private static partial uint PowerReadDCValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);
    [LibraryImport("kernel32")]
    private static partial nint LocalFree(nint handle);
}
