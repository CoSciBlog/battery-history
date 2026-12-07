using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace BatteryHistory.Integration.Tests;

public sealed class DatabaseLifecycleTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public void CorruptInputCannotBeOverwrittenByInitialization()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-invalid-db-");
        try
        {
            var file = Path.Combine(directory.FullName, "corrupt.sqlite");
            var content = new byte[4096];
            Array.Fill(content, (byte)0xab);
            File.WriteAllBytes(file, content);
            Assert.Throws<SqliteException>(() => new SqliteDatabase(file).Initialize());
            Assert.Equal(content, File.ReadAllBytes(file));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void PendingBenchmarksOutliveAnyInMemoryNotificationLimit()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-finalizing-");
        try
        {
            var file = Path.Combine(directory.FullName, "history.sqlite");
            var database = new SqliteDatabase(file);
            database.Initialize();
            var store = new SqliteHistoryStore(database);
            var now = DateTimeOffset.UtcNow;
            var runs = Enumerable.Range(0, 40).Select(index => new BenchmarkRun(Guid.NewGuid(),
                new("Fixture", null, null, null, null, null, null, null), BenchmarkState.Finalizing,
                now.AddSeconds(index), now.AddMinutes(2), null, null, [])).ToArray();
            foreach (var run in runs)
                store.SaveBenchmark(run);
            store = new SqliteHistoryStore(new SqliteDatabase(file));
            foreach (var expected in runs)
            {
                var next = Assert.IsType<BenchmarkRun>(store.NextBenchmarkToFinalize());
                Assert.Equal(expected.Id, next.Id);
                store.SaveBenchmark(next with { State = BenchmarkState.Completed });
            }
            Assert.Null(store.NextBenchmarkToFinalize());
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void MigrationPreservesAnIntegrityCheckedBackupAndKeepsTheSampleCountInSync()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-upgrade-");
        try
        {
            var file = Path.Combine(directory.FullName, "history.sqlite");
            var backups = Path.Combine(directory.FullName, "backups");
            var database = new SqliteDatabase(file, backups);
            database.Initialize();
            using (var connection = database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    DROP TRIGGER count_sample_insert;
                    DROP TRIGGER count_sample_delete;
                    DROP TABLE sample_tally;
                    DROP INDEX benchmark_pending;
                    DELETE FROM schema_history WHERE version=10;
                    PRAGMA user_version=9;
                    INSERT INTO devices VALUES(1,1000);
                    INSERT INTO samples VALUES(1,1,1000,1,2,0,'{}',0,NULL);
                    """;
                command.ExecuteNonQuery();
            }
            database.Initialize();
            var previous = new SqliteDatabase(Assert.Single(Directory.GetFiles(backups, "*.sqlite")));
            Assert.Equal(["ok"], previous.CheckIntegrity());
            Assert.Equal(new HistoryStatus(9, null, 1), new SqliteHistoryStore(previous).GetStatus());
            var live = new SqliteHistoryStore(database);
            Assert.Equal(1, live.GetStatus().Samples);

            var lockFile = Path.Combine(directory.FullName, "collector.lock");
            using (File.Open(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Assert.Throws<IOException>(() => database.PurgeHistory("measurements"));
            database.PurgeHistory("measurements");
            Assert.Equal(0, live.GetStatus().Samples);
            Assert.Equal(1, new SqliteHistoryStore(previous).GetStatus().Samples);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void MigrateWriteReadReopenAndCheckIntegrity()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-integration-");
        try
        {
            var paths = StoragePaths.Resolve(["--portable"], applicationDirectory: directory.FullName);
            using var services = new ServiceCollection()
                .AddSingleton(paths)
                .AddBatteryHistoryDatabase()
                .BuildServiceProvider(validateScopes: true);
            var database = services.GetRequiredService<SqliteDatabase>();

            database.Initialize();
            database.Initialize();

            using (var connection = database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA foreign_keys;";
                Assert.Equal(1L, command.ExecuteScalar());
                command.CommandText = "PRAGMA journal_mode;";
                Assert.Equal("wal", command.ExecuteScalar());
                command.CommandText = "SELECT max(version) FROM schema_history;";
                Assert.Equal((long)SqliteDatabase.CurrentSchemaVersion, command.ExecuteScalar());
                command.CommandText = "CREATE TABLE test_readings (id INTEGER PRIMARY KEY, label TEXT NOT NULL);";
                command.ExecuteNonQuery();

                using var transaction = connection.BeginTransaction();
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO test_readings (label) VALUES ($label);";
                command.Parameters.AddWithValue("$label", "local-test");
                Assert.Equal(1, command.ExecuteNonQuery());
                transaction.Commit();
            }

            using (var connection = database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT label FROM test_readings;";
                Assert.Equal("local-test", command.ExecuteScalar());
            }

            Assert.Equal(["ok"], database.CheckIntegrity());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
