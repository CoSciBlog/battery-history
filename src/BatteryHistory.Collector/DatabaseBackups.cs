using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;

namespace BatteryHistory.Collector;

internal sealed class DatabaseBackups(StoragePaths paths, SqliteDatabase database)
{
    internal DatabaseBackup Create()
    {
        var directory = BackupDirectory();
        var name = NewName("backup");
        var target = Path.Combine(directory, name);
        database.BackupTo(target);
        return Describe(new FileInfo(target));
    }

    internal DatabaseBackup[] List()
    {
        var directory = BackupDirectory();
        return new DirectoryInfo(directory).EnumerateFiles("backup-*.sqlite", SearchOption.TopDirectoryOnly)
            .Where(item => ValidName(item.Name) && (item.Attributes & FileAttributes.ReparsePoint) == 0)
            .OrderByDescending(item => item.CreationTimeUtc).Take(50).Select(Describe).ToArray();
    }

    internal DatabaseBackup? Restore(string name)
    {
        if (!ValidName(name))
            return null;
        var directory = BackupDirectory();
        var backup = new FileInfo(Path.Combine(directory, name));
        if (!backup.Exists || (backup.Attributes & FileAttributes.ReparsePoint) != 0)
            return null;
        var destination = Path.Combine(directory, NewName("restored"));
        SqliteDatabase.RestoreToNewDatabase(backup.FullName, destination);
        return Describe(new(destination));
    }

    private string BackupDirectory()
    {
        var directory = Directory.CreateDirectory(paths.Backups);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException("Backup directory must be a regular directory.");
        return directory.FullName;
    }

    private static DatabaseBackup Describe(FileInfo file) => new(file.Name, file.Length, file.CreationTimeUtc);

    private static string NewName(string prefix) => FormattableString.Invariant(
        $"{prefix}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.sqlite");

    private static bool ValidName(string name) =>
        name is { Length: >= 20 and <= 80 } && name.StartsWith("backup-", StringComparison.Ordinal) &&
        name.EndsWith(".sqlite", StringComparison.Ordinal) &&
        name.AsSpan(7, name.Length - 14).ToString().All(character => char.IsAsciiHexDigit(character) || character == '-');
}
