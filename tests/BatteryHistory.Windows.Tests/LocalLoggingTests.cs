using Serilog.Events;

namespace BatteryHistory.Windows.Tests;

public sealed class LocalLoggingTests
{
    [Fact]
    public void FileLogWritesStructuredEventsAndFiltersDebug()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-logs-");
        try
        {
            using (var logger = LocalLogging.Create(directory.FullName, "test"))
            {
                logger.Write(LogEventLevel.Debug, "Hidden debug event");
                logger.Information("Observed state {State}", "Ready");
            }

            var log = File.ReadAllText(Assert.Single(directory.GetFiles("*.jsonl")).FullName);
            Assert.Contains("\"State\":\"Ready\"", log, StringComparison.Ordinal);
            Assert.DoesNotContain("Hidden debug event", log, StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
