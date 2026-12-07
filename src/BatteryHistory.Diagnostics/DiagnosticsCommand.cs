using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Domain;
using BatteryHistory.Persistence;
using BatteryHistory.Windows;
using Microsoft.Data.Sqlite;

namespace BatteryHistory.Diagnostics;

internal static class DiagnosticsCommand
{
    private static readonly JsonSerializerOptions Pretty = new(CollectorProtocol.Json) { WriteIndented = true };

    internal static async Task<int> RunAsync(string[] args, CancellationToken token)
    {
        if (args.Contains("--help", StringComparer.Ordinal))
        {
            Console.WriteLine("""
                Battery History Diagnostics
                  [--json | --text] [--demo | --wmi]
                  --ipc [--installed | --portable] [--instance NAME] [--from UTC --until UTC] [--limit N]
                  --end-session [--installed | --portable] [--instance NAME]
                  --db PATH [--from UTC --until UTC] [--limit N]
                  --backup SOURCE DESTINATION
                  --restore BACKUP NEW-DATABASE
                  --purge-history PATH measurements|sessions|applications|benchmarks --confirm
                  --verify-history-load NEW-DIRECTORY
                """);
            return 0;
        }

        try
        {
            if (args.Length == 2 && args[0] == "--verify-history-load")
            {
                HistoryLoadCheck.Run(args[1]);
                return 0;
            }
            if (args.Length == 4 && args[0] == "--purge-history" && args[3] == "--confirm")
            {
                new SqliteDatabase(args[1]).PurgeHistory(args[2]);
                Console.WriteLine("The selected history was deleted from the stopped Collector database.");
                return 0;
            }
            if (args.Length == 3 && args[0] is "--backup" or "--restore")
            {
                if (args[0] == "--backup")
                    new SqliteDatabase(args[1]).BackupTo(args[2]);
                else
                    SqliteDatabase.RestoreToNewDatabase(args[1], args[2]);
                Console.WriteLine("SQLite copy passed its integrity check.");
                return 0;
            }

            var clock = TimeProvider.System;
            var arguments = Parse(args);
            var demo = arguments.ContainsKey("--demo");
            var ipc = arguments.ContainsKey("--ipc") || arguments.ContainsKey("--end-session");
            var direct = arguments.GetValueOrDefault("--db");
            if (demo && (ipc || direct is not null) || ipc && direct is not null)
                throw new ArgumentException("Select only one diagnostic mode.");

            var from = Date(arguments.GetValueOrDefault("--from"), clock.GetUtcNow().AddDays(-1));
            var until = Date(arguments.GetValueOrDefault("--until"), clock.GetUtcNow().AddSeconds(1));
            var limit = arguments.TryGetValue("--limit", out var value)
                ? int.Parse(value!, NumberStyles.None, CultureInfo.InvariantCulture) : 10;
            if (limit is < 1 or > CollectorProtocol.MaximumPageSize || from >= until)
                throw new ArgumentException("Invalid range or result limit.");

            object? details = null;
            BatterySnapshot? snapshot = null;
            MachineStatus? machine = null;
            var result = 0;
            if (ipc)
            {
                var client = new CollectorPipeClient(arguments.GetValueOrDefault("--instance") ?? CollectorPipe.DefaultInstance(args),
                    arguments.ContainsKey("--installed"));
                if (arguments.ContainsKey("--end-session"))
                {
                    var reply = await client.RequestAsync(new(CollectorProtocol.Version, CollectorOperation.EndSession), token)
                        .ConfigureAwait(false);
                    details = reply;
                    result = reply.Error is null ? 0 : 1;
                }
                else
                {
                    var responses = new Dictionary<CollectorOperation, CollectorReply>();
                    var status = await client.RequestAsync(new(CollectorProtocol.Version, CollectorOperation.Status), token)
                        .ConfigureAwait(false);
                    responses.Add(CollectorOperation.Status, status);
                    if (status.Error is null)
                    {
                        foreach (var operation in new[] { CollectorOperation.Current, CollectorOperation.Capabilities, CollectorOperation.CurrentSession,
                            CollectorOperation.History, CollectorOperation.Sessions, CollectorOperation.SystemSessions, CollectorOperation.Settings })
                        {
                            responses.Add(operation, await client.RequestAsync(new(CollectorProtocol.Version, operation, from, until, limit),
                                token).ConfigureAwait(false));
                        }

                        var observation = responses[CollectorOperation.Current].ReadData<Observation>();
                        snapshot = observation?.Snapshot;
                        machine = observation?.Machine;
                    }

                    details = responses;
                    result = responses.Values.All(response => response.Error is null) ? 0 : 1;
                }
            }
            else if (direct is not null)
            {
                var database = new SqliteDatabase(direct);
                var storage = new SqliteHistoryStore(database);
                var checkpoint = storage.ReadCheckpoint();
                snapshot = checkpoint?.Last.Snapshot;
                machine = checkpoint?.Last.Machine;
                details = new
                {
                    Database = storage.GetStatus(), Integrity = database.CheckIntegrity(), CurrentSession = checkpoint?.Current,
                    History = storage.ReadBatteryHistory(from, until, limit), Sessions = storage.ReadSessions(from, until, limit),
                    SystemSessions = storage.ReadSystemSessions(from, until, limit)
                };
            }
            else
            {
                IBatteryProvider provider = demo ? new DemoBatteryProvider(clock) :
                    new WindowsBatteryProvider(clock, new(), useNative: !arguments.ContainsKey("--wmi"));
                snapshot = await provider.ReadAsync(token).ConfigureAwait(false);
                if (!demo)
                    machine = new WindowsSystemStatus(clock).Read(MachinePowerState.Awake);
            }

            var response = new
            {
                OperatingSystem = RuntimeInformation.OSDescription,
                OperatingSystemArchitecture = RuntimeInformation.OSArchitecture.ToString(),
                ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                Framework = RuntimeInformation.FrameworkDescription,
                SetupApiAvailable = WindowsApiAvailability.CanEnumerateBatteryInterfaces(),
                GetSystemPowerStatusAvailable = WindowsApiAvailability.CanReadSystemPowerStatus(),
                Demo = demo,
                Snapshot = snapshot,
                Machine = machine,
                Details = details
            };

            if (arguments.ContainsKey("--text"))
            {
                Console.WriteLine(demo ? "Battery History – DEMO DATA" : "Battery History – real Windows data");
                Console.WriteLine($"{response.OperatingSystem}, process {response.ProcessArchitecture}, {response.Framework}");
                if (snapshot is not null)
                {
                    Console.WriteLine($"{snapshot.CapturedAt:O} | {snapshot.Presence} | {snapshot.Power} | {snapshot.Source} | {snapshot.Total.Quality}");
                    Console.WriteLine($"Total: {Format(snapshot.Total.Percent, "%")}, {Format(snapshot.Total.PowerW, "W")}");
                    foreach (var battery in snapshot.Batteries)
                    {
                        Console.WriteLine($"{battery.Model ?? battery.Id} ({battery.Source}, {battery.Charge}, {battery.Quality})");
                        Console.WriteLine($"  {Format(battery.Percent, "%")} | {Format(battery.RemainingWh, "Wh")} | " +
                            $"{Format(battery.PowerW, "W")} | {Format(battery.VoltageV, "V")} | {Format(battery.TemperatureC, "°C")}");
                    }
                }

                if (details is not null)
                    Console.WriteLine(JsonSerializer.Serialize(details, Pretty));
            }
            else
            {
                Console.WriteLine(JsonSerializer.Serialize(response, Pretty));
            }

            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException
            or ArgumentException or FormatException or OverflowException or InvalidOperationException)
        {
            Console.Error.WriteLine($"Battery History Diagnostics failed ({exception.GetType().Name}). Use --help for syntax.");
            return 2;
        }
    }

    private static DateTimeOffset Date(string? text, DateTimeOffset fallback) =>
        text is null ? fallback : DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();

    private static string Format(double? value, string unit) =>
        value.HasValue ? string.Create(CultureInfo.CurrentCulture, $"{value.Value:0.###} {unit}") : "unknown";

    private static Dictionary<string, string?> Parse(string[] args)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index++)
        {
            var option = args[index];
            var value = option switch
            {
                "--json" or "--text" or "--demo" or "--wmi" or "--ipc" or "--installed" or "--portable" or "--end-session" => null,
                "--instance" or "--from" or "--until" or "--limit" or "--db" when index + 1 < args.Length => args[++index],
                _ => throw new ArgumentException("Unknown or incomplete diagnostic option.")
            };
            settings.Add(option, value);
        }

        return settings;
    }
}
