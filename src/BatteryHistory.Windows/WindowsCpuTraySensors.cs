using System.Management;
using System.Runtime.InteropServices;

namespace BatteryHistory.Windows;

public readonly record struct CpuTrayReadings(double? RatedTdpWatts, double? PackageWatts, double? EcTemperatureCelsius);

public static class WindowsCpuTraySensors
{
    private static readonly Lazy<double?> RatedTdp = new(ReadRatedTdp);

    public static async Task<CpuTrayReadings> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var power = await WindowsEnergyMeter.ReadAsync(WindowsEnergyMeter.IsPackage, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return new(RatedTdp.Value, power, ReadEcTemperature());
    }

    private static double? ReadRatedTdp()
    {
        try
        {
            var processors = WindowsManagement.Read(@"root\cimv2", "SELECT Name FROM Win32_Processor", 2);
            return processors is [var processor] && WindowsManagement.Text(processor.GetValueOrDefault("Name")) is string name
                ? KnownTdp(name) : null;
        }
        catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Manufacturer default TDP for these CPU models.
    internal static double? KnownTdp(string name) =>
        MatchesModel(name, "AMD Ryzen AI 9 HX 470") || MatchesModel(name, "AMD Ryzen AI 9 HX 370") ? 28 : null;

    private static bool MatchesModel(string name, string model) =>
        name.Equals(model, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith(model + " w/ ", StringComparison.OrdinalIgnoreCase);

    private static double? ReadEcTemperature()
    {
        const string counter = @"\Thermal Zone Information(*)\High Precision Temperature";
        using var counters = new PdhCounters();
        counters.Add(counter);
        counters.Collect();
        var (_, value) = counters.Read(counter)
            .FirstOrDefault(sample => sample.Instance.Equals(@"\_SB.ECTZ", StringComparison.OrdinalIgnoreCase));
        return value is >= 2232 and <= 4232 ? Math.Round(value / 10 - 273.15, 1) : null;
    }
}
