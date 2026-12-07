using System.Diagnostics;
using System.Text.Json;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;

namespace BatteryHistory.Diagnostics;

internal static class HistoryLoadCheck
{
    internal static void Run(string root)
    {
        if (Directory.Exists(root) || File.Exists(root))
            throw new IOException("Choose a new directory for the synthetic fixture.");
        var directory = Directory.CreateDirectory(root);
        var epoch = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        foreach (var days in new[] { 1, 30, 365, 1460 })
        {
            var target = Path.Combine(directory.FullName, FormattableString.Invariant($"synthetic-{days}-days.sqlite"));
            var database = new SqliteDatabase(target);
            database.Initialize();
            var build = Stopwatch.StartNew();
            using (var connection = database.Open())
            using (var transaction = connection.BeginTransaction())
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.Parameters.AddWithValue("$base", epoch.ToUnixTimeMilliseconds());
                command.Parameters.AddWithValue("$days", days);
                command.CommandText = """
                    INSERT INTO devices VALUES(1,$base);
                    INSERT INTO batteries VALUES('fixture-a',1,'Fixture','Bay A','Li-Ion',$base,$base),
                                               ('fixture-b',1,'Fixture','Bay B','Li-Ion',$base,$base);
                    WITH RECURSIVE n(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM n WHERE i+1 < $days*144)
                    INSERT INTO samples SELECT i+1,1,$base+i*600000,1,2,0,
                        json_object('Percent',i%101,'PowerW',-(5+i%15),'Quality',1,'Charge',3),0,NULL FROM n;
                    INSERT INTO battery_samples
                    SELECT s.id,b.id,0,1,0,(s.id-1)%101,((s.id-1)%101)*.45,45,50,-6,12,100,NULL,3,NULL
                    FROM samples s CROSS JOIN batteries b;
                    WITH RECURSIVE n(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM n WHERE i+1 < $days)
                    INSERT INTO system_sessions SELECT printf('%08x-0000-0000-0000-000000000001',i),1,
                        $base+i*86400000,$base+(i+1)*86400000,
                        json_object('Id',printf('%08x-0000-0000-0000-000000000001',i),'BootKind',1,
                          'StartedAt',strftime('%Y-%m-%dT%H:%M:%fZ',$base/1000+i*86400,'unixepoch'),
                          'EndedAt',strftime('%Y-%m-%dT%H:%M:%fZ',$base/1000+(i+1)*86400,'unixepoch')) FROM n;
                    WITH RECURSIVE blocks(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM blocks WHERE i+1 < $days*6)
                    INSERT INTO energy_sessions SELECT printf('%08x-0000-0000-0000-000000000002',i),
                        printf('%08x-0000-0000-0000-000000000001',i/6),
                        $base+i*14400000,$base+(i+1)*14400000,0,1,3,
                        json_object('Id',printf('%08x-0000-0000-0000-000000000002',i),
                          'SystemId',printf('%08x-0000-0000-0000-000000000001',i/6),
                          'StartedAt',strftime('%Y-%m-%dT%H:%M:%fZ',$base/1000+i*14400,'unixepoch'),
                          'EndedAt',strftime('%Y-%m-%dT%H:%M:%fZ',$base/1000+(i+1)*14400,'unixepoch'),
                          'ElapsedSeconds',14400,'ActiveSeconds',14400,'Power',1,'Charge',3,'Presence',2,
                          'BatteryIds',json_array('fixture-a','fixture-b')) FROM blocks;
                    WITH RECURSIVE apps(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM apps WHERE i<32)
                    INSERT INTO tracked_applications SELECT i,'fixture',printf('fixture-%d.exe',i),0,NULL,0 FROM apps;
                    INSERT INTO tracked_processes
                    SELECT id,id,'fixture',1,id,$base,executable,$base+$days*86400000,NULL FROM tracked_applications;
                    WITH RECURSIVE moments(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM moments WHERE i+1 < $days*4)
                    INSERT INTO application_resources
                    SELECT p.id,$base+i*21600000,10,5,20,0,96,0,0,0 FROM moments CROSS JOIN tracked_processes p;
                    """;
                command.ExecuteNonQuery();
                transaction.Commit();
            }

            var buildMs = build.ElapsedMilliseconds;
            var store = new SqliteHistoryStore(database);
            var end = epoch.AddDays(days);
            var verify = Stopwatch.StartNew();
            var global = store.ReadSeries(epoch, end, HistoryMetric.Percent, null, 128);
            var probe = store.ReadSeries(epoch, epoch.AddMinutes(40), HistoryMetric.Percent, "fixture-a", 1).Points.Single();
            var sessions = store.FindSessions(epoch, end, new(SessionKind.Discharging), 24);
            var chartMs = verify.ElapsedMilliseconds;
            var count = store.GetStatus().Samples;
            using var reader = database.Open(readOnly: true);
            using var query = reader.CreateCommand();
            query.CommandText = "SELECT json_array((SELECT count(*) FROM energy_sessions),(SELECT count(*) FROM application_resources));";
            var related = JsonSerializer.Deserialize<long[]>((string)query.ExecuteScalar()!)!;
            if (count != (long)days * 144 || global.Points.Sum(point => (long)point.Count) != count ||
                global.Points.Min(point => point.Minimum) != 0 || global.Points.Max(point => point.Maximum) != 100 ||
                probe is not { Minimum: 0, Maximum: 3, Mean: 1.5, Count: 4 } ||
                related[0] != days * 6 || related[1] != days * 128 || sessions.Items.Length != Math.Min(24, days * 6) ||
                !database.CheckIntegrity().SequenceEqual(["ok"], StringComparer.Ordinal))
                throw new InvalidDataException("A synthetic history fixture failed its aggregation or integrity checks.");
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                Days = days, Samples = count, EnergySessions = related[0], ApplicationRows = related[1],
                DatabaseBytes = new FileInfo(target).Length, BuildMs = buildMs, ChartMs = chartMs, Integrity = "ok"
            }));
        }
    }
}
