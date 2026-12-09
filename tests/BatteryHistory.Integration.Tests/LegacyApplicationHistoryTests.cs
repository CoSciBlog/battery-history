using BatteryHistory.Persistence;

namespace BatteryHistory.Integration.Tests;

public sealed class LegacyApplicationHistoryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("BatteryHistory-legacy-apps-");

    [Fact]
    public void LeavesLegacyRowsInPlaceUntilExplicitOfflineDeletion()
    {
        var database = new SqliteDatabase(Path.Combine(_root.FullName, "history.sqlite"));
        var store = new SqliteHistoryStore(database);
        store.Initialize();
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tracked_applications(id, owner, executable, category) VALUES(1, 'user', 'example.exe', 0);
            INSERT INTO tracked_processes(id, application_id, boot, windows_session, pid, started_utc, executable, last_utc)
                VALUES(1, 1, 'boot', 1, 123, 0, 'example.exe', 1000);
            INSERT INTO application_resources(process_id, utc, seconds, foreground) VALUES(1, 1000, 1, 1);
            """;
        command.ExecuteNonQuery();

        store.CompactTelemetry(DateTimeOffset.UtcNow, new(), 20, TestContext.Current.CancellationToken);
        command.CommandText = "SELECT count(*) FROM application_resources;";
        Assert.Equal(1L, command.ExecuteScalar());

        database.PurgeHistory("applications");
        Assert.Equal(0L, command.ExecuteScalar());
        Assert.Equal(["ok"], database.CheckIntegrity());
    }

    public void Dispose() => _root.Delete(recursive: true);
}
