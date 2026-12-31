using System.Globalization;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Persistence;

public sealed class SqliteDatabase(string databaseFile, string? upgradeBackupDirectory = null)
{
    public const int CurrentSchemaVersion = 11;

    private readonly string _databaseFile = Path.GetFullPath(databaseFile);
    internal bool UsesSampleTally { get; private set; }

    public SqliteConnection Open(bool readOnly = false)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databaseFile,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 3,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate
        };
        var connection = new SqliteConnection(connectionString.ToString());

        try
        {
            if (!readOnly)
                Directory.CreateDirectory(Path.GetDirectoryName(_databaseFile)!);
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        if (!string.Equals(command.ExecuteScalar() as string, "wal", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The battery history database could not enable WAL mode.");
        }

        using var transaction = connection.BeginTransaction(deferred: false);
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (version < 0 || version > CurrentSchemaVersion)
            throw new InvalidOperationException($"Unsupported database schema version {version}.");

        if (version < CurrentSchemaVersion)
        {
            command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_schema WHERE name NOT LIKE 'sqlite_%');";
            if (Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
            {
                var folder = upgradeBackupDirectory ?? Path.Combine(Path.GetDirectoryName(_databaseFile)!, "backups");
                var name = FormattableString.Invariant($"backup-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.sqlite");
                BackupTo(Path.Combine(folder, name));
            }
        }

        for (var next = version + 1; next <= CurrentSchemaVersion; next++)
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"BatteryHistory.Persistence.Migrations.{next:000}.sql");
            using var stream = typeof(SqliteDatabase).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidDataException($"Missing database migration {next}.");
            using var reader = new StreamReader(stream);
            command.CommandText = reader.ReadToEnd();
            if (next == 11)
                SqliteHistoryStore.BackfillShutdownSessions(command);
            else
                command.ExecuteNonQuery();
            command.CommandText = "INSERT INTO schema_history VALUES ($version, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));";
            command.Parameters.AddWithValue("$version", next);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
            command.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {next};");
            command.ExecuteNonQuery();
        }

        transaction.Commit();
        UsesSampleTally = true;
    }

    public IReadOnlyList<string> CheckIntegrity()
    {
        using var connection = Open(readOnly: true);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        using var reader = command.ExecuteReader();
        var results = new List<string>();
        while (reader.Read())
        {
            results.Add(reader.GetString(0));
        }

        return results;
    }

    public void BackupTo(string destination)
    {
        var target = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(target)!;
        if (File.Exists(target))
            throw new IOException("The destination database already exists.");
        Directory.CreateDirectory(parent);
        var temporary = Path.Combine(parent, $".battery-history-{Guid.NewGuid():N}.sqlite");
        try
        {
            using (var source = Open(readOnly: true))
            using (var copy = new SqliteDatabase(temporary).Open())
            {
                source.BackupDatabase(copy);
            }

            var database = new SqliteDatabase(temporary);
            if (!database.CheckIntegrity().SequenceEqual(["ok"], StringComparer.Ordinal))
                throw new InvalidDataException("The SQLite copy did not pass its integrity check.");

            File.Move(temporary, target, overwrite: false);
        }
        finally
        {
            File.Delete(temporary);
            File.Delete(temporary + "-wal");
            File.Delete(temporary + "-shm");
        }
    }

    public static void RestoreToNewDatabase(string backup, string destination) =>
        new SqliteDatabase(backup).BackupTo(destination);

    public void PurgeHistory(string scope)
    {
        var statements = scope switch
        {
            "measurements" => """
                DELETE FROM samples;
                DELETE FROM battery_rollups;
                DELETE FROM battery_health;
                DELETE FROM measurement_gaps;
                """,
            "sessions" => """
                DELETE FROM energy_sessions;
                DELETE FROM system_sessions;
                DELETE FROM recorder_state;
                DELETE FROM system_events;
                """,
            "applications" => "DELETE FROM tracked_applications; DELETE FROM application_samples; DELETE FROM applications;",
            "benchmarks" => "DELETE FROM benchmark_runs;",
            _ => throw new ArgumentException("Unknown history scope.", nameof(scope))
        };
        var folder = Path.GetDirectoryName(_databaseFile)!;
        if (!File.Exists(_databaseFile))
            throw new FileNotFoundException("The selected database does not exist.");
        using var lease = File.Open(Path.Combine(folder, "collector.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA secure_delete=ON;";
        command.ExecuteNonQuery();
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            command.Transaction = transaction;
            command.CommandText = "PRAGMA user_version;";
            if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != CurrentSchemaVersion)
                throw new InvalidOperationException("Open the database with the current Collector before maintenance.");
            command.CommandText = statements;
            command.ExecuteNonQuery();
            transaction.Commit();
        }
        command.Transaction = null;
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        command.ExecuteNonQuery();
    }
}
