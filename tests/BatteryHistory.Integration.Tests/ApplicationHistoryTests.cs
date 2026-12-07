using BatteryHistory.Contracts;
using BatteryHistory.Persistence;

namespace BatteryHistory.Integration.Tests;

public sealed class ApplicationHistoryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("BatteryHistory-apps-");

    [Fact]
    public void SeparatesBootsAndOperatorsAndGroupsResourcesWithoutDoubleCountingRuntime()
    {
        var database = new SqliteDatabase(Path.Combine(_root.FullName, "apps.sqlite"));
        var store = new SqliteHistoryStore(database);
        store.Initialize();
        var now = DateTimeOffset.UnixEpoch.AddDays(10);
        var started = now.AddSeconds(-10);
        var token = TestContext.Current.CancellationToken;
        ProcessObservation Process(int pid, string file, double foreground, double cpu) =>
            new(pid, started, file, 10, foreground, cpu, null, 300, null, 10, 5);
        var first = Process(4, "chrome.exe", 7, 3);
        store.WriteProcesses("operator-a", "boot-a", 1, now, [first, Process(5, "chrome_proxy.exe", 0, 2)]);
        store.WriteProcesses("operator-b", "boot-a", 1, now, [first]);
        store.WriteProcesses("operator-a", "boot-b", 1, now.AddSeconds(15), [first]);
        var end = now.AddMinutes(1);
        var result = store.ReadApplications("operator-a", started, end, new(), 10, token);
        var item = Assert.Single(result.Items);
        Assert.Equal("chrome.exe", item.Executable);
        Assert.Equal(20, item.RunningSeconds);
        Assert.Equal(14, item.ForegroundSeconds);
        Assert.Equal(4, item.MeanCpu);
        Assert.Equal(3, item.ProcessCount);
        Assert.Null(item.MeanGpu);
        Assert.Equal(3, store.ReadApplication("operator-a", item.Id, started, end, token).Processes.Length);
        Assert.Empty(store.ReadApplication("operator-b", item.Id, started, end, token).Processes);
        Assert.False(store.SaveClassification("operator-b", new(item.Id, ApplicationCategory.Other, "Wrong")));
        Assert.True(store.SaveClassification("operator-a", new(item.Id, ApplicationCategory.Other, "Research")));
        Assert.Single(store.ReadApplications("operator-a", started, end, new(Search: "Research"), 10, token).Items);
        store.DeleteApplications("operator-a", store.ReadPreferences() with { TrackApplications = false });
        Assert.Empty(store.ReadApplications("operator-a", started, end, new(), 10, token).Items);
        Assert.Single(store.ReadApplications("operator-b", started, end, new(), 10, token).Items);
        Assert.Equal(["ok"], database.CheckIntegrity());
    }

    [Fact]
    public void RejectsFullPathsAndNonExecutableContent()
    {
        Assert.True(ApplicationTelemetryValidation.IsExecutable("LM Studio.exe"));
        Assert.False(ApplicationTelemetryValidation.IsExecutable(@"C:\Users\some-user\sample.exe"));
        Assert.False(ApplicationTelemetryValidation.IsExecutable("https://example.org/a.exe"));
        Assert.False(ApplicationTelemetryValidation.IsExecutable("title\r.exe"));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
