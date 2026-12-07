using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace BatteryHistory.Windows;

public static class LocalLogging
{
    public static Logger Create(string logDirectory, string component, LogEventLevel minimum = LogEventLevel.Information)
    {
        Directory.CreateDirectory(logDirectory);
        return new LoggerConfiguration()
            .MinimumLevel.Is(minimum)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Warning)
            .Enrich.WithProperty("Component", component)
            .WriteTo.File(
                new JsonFormatter(renderMessage: true),
                Path.Combine(logDirectory, $"{component}-.jsonl"),
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 4 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 5)
            .CreateLogger();
    }
}
