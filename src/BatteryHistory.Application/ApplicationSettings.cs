using System.Text.Json;
using System.Text.Json.Serialization;

namespace BatteryHistory.Application;

public enum AppTheme
{
    System,
    Light,
    Dark
}

public sealed record ApplicationSettings(AppTheme Theme = AppTheme.System)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter<AppTheme>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static ApplicationSettings Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<ApplicationSettings>(stream, JsonOptions)
                ?? throw new JsonException("The settings file must contain a JSON object.");
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new();
        }
    }
}
