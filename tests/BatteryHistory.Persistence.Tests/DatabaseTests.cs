namespace BatteryHistory.Persistence.Tests;

public sealed class DatabaseTests
{
    [Fact]
    public void FutureSchemaIsRejected()
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-schema-");
        try
        {
            var database = new SqliteDatabase(Path.Combine(directory.FullName, "db.sqlite"));
            using (var connection = database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA user_version = 999;";
                command.ExecuteNonQuery();
            }

            Assert.Throws<InvalidOperationException>(database.Initialize);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
