using System.Globalization;
using System.Management;

namespace BatteryHistory.Windows;

internal static class WindowsManagement
{
    internal static Dictionary<string, object?>[] Read(string scope, string query, int limit)
    {
        using var searcher = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query),
            new System.Management.EnumerationOptions { ReturnImmediately = true, Rewindable = false, Timeout = TimeSpan.FromSeconds(2) });
        using var rows = searcher.Get();
        var result = new List<Dictionary<string, object?>>();
        foreach (ManagementObject row in rows)
        {
            using (row)
                result.Add(row.Properties.Cast<PropertyData>().ToDictionary(property => property.Name, property => (object?)property.Value,
                    StringComparer.OrdinalIgnoreCase));
            if (result.Count >= limit)
                break;
        }
        return [.. result];
    }

    internal static double? Number(object? value) => value is IConvertible && double.TryParse(
        Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
        double.IsFinite(number) ? number : null;

    internal static string? Text(object? value)
    {
        var text = value as string;
        return string.IsNullOrWhiteSpace(text) ? null : new string(text.Trim().Where(character => !char.IsControl(character)).Take(128).ToArray());
    }
}
