using System.Security.Cryptography;
using System.Text;
using BatteryHistory.Domain;

namespace BatteryHistory.Windows;

internal sealed record RawBattery(
    string Id, BatterySource Source, bool Relative, uint? Capacity, uint? Full, uint? Design, int? Rate,
    uint? Voltage, uint? Cycles, uint? Temperature, uint? Seconds, uint? State,
    string? Manufacturer, string? Model, string? Chemistry);

internal static class BatteryNormalization
{
    internal static BatteryReading Convert(RawBattery raw)
    {
        var capacity = Known(raw.Capacity);
        var full = Known(raw.Full);
        var design = Known(raw.Design);
        var rate = raw.Rate is int value && value != int.MinValue ? value : (int?)null;
        var voltage = Known(raw.Voltage);
        var cycles = Known(raw.Cycles);
        var temperature = Known(raw.Temperature);
        var seconds = Known(raw.Seconds);
        var charge = Charge(raw.State, rate);
        var quality = capacity.HasValue || rate.HasValue || voltage.HasValue || full.HasValue || design.HasValue
            ? DataQuality.Measured : DataQuality.Unavailable;
        if (raw.Relative || capacity is null || rate is null || voltage is null)
            quality |= DataQuality.Partial;

        return new(raw.Id, raw.Source, quality, raw.Manufacturer, raw.Model, raw.Chemistry, raw.Relative,
            capacity >= 0 && full > 0 ? Math.Clamp(100d * capacity.Value / full.Value, 0, 100) : null,
            raw.Relative ? null : capacity / 1000d,
            raw.Relative ? null : full / 1000d,
            raw.Relative ? null : design / 1000d,
            raw.Relative ? null : rate / 1000d,
            voltage > 0 ? voltage / 1000d : null,
            cycles is > 0 and <= int.MaxValue ? (int)cycles.Value : null,
            temperature > 0 ? temperature / 10d - 273.15 : null,
            charge,
            charge == ChargeState.Discharging ? seconds : null);
    }

    internal static ChargeState Charge(uint? state, int? rate)
    {
        var charging = (state.GetValueOrDefault() & 4) != 0;
        var discharging = (state.GetValueOrDefault() & 2) != 0;
        if (charging && discharging)
            return ChargeState.Mixed;
        if (charging || rate > 0)
            return ChargeState.Charging;
        if (discharging || rate < 0)
            return ChargeState.Discharging;
        return rate == 0 ? ChargeState.Idle : ChargeState.Unknown;
    }

    internal static uint? Known(uint? value) => value == uint.MaxValue ? null : value;

    internal static string HashId(string kind, string value) =>
        kind + "-" + System.Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
}
