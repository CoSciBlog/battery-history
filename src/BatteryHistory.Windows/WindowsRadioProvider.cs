using System.Runtime.InteropServices;
using BatteryHistory.Contracts;
using global::Windows.Devices.Radios;

namespace BatteryHistory.Windows;

public static class WindowsRadioProvider
{
    public static async Task<HardwareFrame[]> ReadAsync(DateTimeOffset utc, bool bluetooth, bool mobile, CancellationToken token)
    {
        if (!bluetooth && !mobile)
            return [];
        IReadOnlyList<Radio>? radios = null;
        try
        {
            radios = await Radio.GetRadiosAsync().AsTask(token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or COMException or InvalidOperationException) { }
        var result = new List<HardwareFrame>(2);
        if (bluetooth)
            result.Add(Frame(radios, RadioKind.Bluetooth, HardwareProvider.Bluetooth, utc));
        if (mobile)
            result.Add(Frame(radios, RadioKind.MobileBroadband, HardwareProvider.Wwan, utc));
        return [.. result];
    }

    private static HardwareFrame Frame(IReadOnlyList<Radio>? radios, RadioKind kind, HardwareProvider provider, DateTimeOffset utc)
    {
        var matches = radios?.Where(radio => radio.Kind == kind).ToArray();
        if (matches is null or { Length: 0 })
            return new(provider, utc, ProviderAvailability.Unavailable, [], "Windows.Devices.Radios");
        var states = matches.Select(radio => radio.State).ToArray();
        var values = new List<HardwareValue> { new(HardwareMetric.InterfaceCount, "radio", matches.Length) };
        if (states.Any(state => state == RadioState.On) || states.All(state => state is RadioState.Off or RadioState.Disabled))
            values.Add(new(HardwareMetric.Enabled, "", states.Any(state => state == RadioState.On) ? 1 : 0));
        return new(provider, utc, ProviderAvailability.Available, [.. values], "Windows.Devices.Radios");
    }
}
