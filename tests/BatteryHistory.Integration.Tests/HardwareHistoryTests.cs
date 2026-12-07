using BatteryHistory.Contracts;
using BatteryHistory.Persistence;

namespace BatteryHistory.Integration.Tests;

public sealed class HardwareHistoryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("BatteryHistory-hardware-");

    [Fact]
    public void MeasuresTimeWeightedHistoryAndRecordsOnlySettingChanges()
    {
        var database = new SqliteDatabase(Path.Combine(_root.FullName, "hardware.sqlite"));
        var store = new SqliteHistoryStore(database);
        store.Initialize();
        var changed = new DateTimeOffset(2026, 9, 5, 14, 0, 0, TimeSpan.Zero);
        HardwareFrame Frame(int offset, double brightness, double refresh) => new(HardwareProvider.Display, changed.AddSeconds(offset),
            ProviderAvailability.Available,
            [new(HardwareMetric.DisplayCount, "", 1), new(HardwareMetric.DisplayName, "one", null, "Internal"),
                new(HardwareMetric.DisplayBrightness, "one", brightness), new(HardwareMetric.DisplayRefresh, "one", refresh)]);
        store.WriteHardware(Frame(10, 40, 60), 10);
        store.WriteHardware(Frame(30, 60, 60), 20);
        store.WriteHardware(Frame(40, 60, 120), 10);
        var end = changed.AddMinutes(2);
        var series = store.ReadHardwareSeries(changed, end, new(HardwareProvider.Display, HardwareMetric.DisplayBrightness, "one"),
            1, TestContext.Current.CancellationToken);
        var bucket = Assert.Single(series.Points);
        Assert.Equal(55, bucket.Mean);
        Assert.Equal(40, bucket.Minimum);
        Assert.Equal(60, bucket.Maximum);
        Assert.Equal(40, bucket.CoveredSeconds);
        var events = store.ReadHardwareEvents(changed, end, 30);
        Assert.Equal(2, events.Count(item => item.Metric == HardwareMetric.DisplayBrightness));
        Assert.Single(events, item => item.Kind == HardwareEventKind.DeviceAdded);
        Assert.Equal("120", events.First(item => item.Metric == HardwareMetric.DisplayRefresh).After);
        store.WriteHardware(new(HardwareProvider.Display, changed.AddSeconds(50), ProviderAvailability.Available,
            [new(HardwareMetric.DisplayCount, "", 0)]), 10);
        Assert.Contains(store.ReadHardwareEvents(changed, end, 30), item => item.Kind == HardwareEventKind.DeviceRemoved);
        var settings = store.ReadPreferences() with { ReservePercent = 20 };
        store.SavePreferences(settings);
        Assert.Equal(20, store.ReadPreferences().ReservePercent);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
