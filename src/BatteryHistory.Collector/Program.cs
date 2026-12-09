using System.Diagnostics;
using BatteryHistory.Application;
using BatteryHistory.Collector;
using BatteryHistory.Persistence;
using BatteryHistory.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

try
{
    var checkHost = args.Contains("--check-host", StringComparer.OrdinalIgnoreCase);
    var hostArguments = args.Where(argument =>
        !string.Equals(argument, "--portable", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(argument, "--installed", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(argument, "--check-host", StringComparison.OrdinalIgnoreCase)).ToArray();
    using var configuration = new ConfigurationManager();
    configuration.AddEnvironmentVariables("BATTERY_HISTORY_");
    configuration.AddCommandLine(hostArguments);
    var paths = StoragePaths.Resolve(args);
    if (args is ["--purge-history", var scope, "--confirm", ..])
    {
        var packagedRoot = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))?.FullName;
        if (packagedRoot is not null && File.Exists(Path.Combine(packagedRoot, "BatteryHistory.portable")))
            paths = StoragePaths.Resolve(["--portable"], applicationDirectory: packagedRoot);
        new SqliteDatabase(paths.DatabaseFile).PurgeHistory(scope);
        return 0;
    }
    if (configuration["StorageRoot"] is { Length: > 0 } overrideRoot)
    {
        if (paths.PortableRoot is not null || args.Contains("--installed", StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("StorageRoot is available only in the console development mode.");
        var root = Path.GetFullPath(overrideRoot);
        paths = new(Path.Combine(root, "data"), Path.Combine(root, "config"), Path.Combine(root, "logs"));
    }

    Log.Logger = LocalLogging.Create(paths.Logs, "collector");
    using var host = CollectorHost.Build(paths, CollectorPipe.DefaultInstance(args), configuration);
    var settings = host.Services.GetRequiredService<IConfiguration>();
    if (checkHost)
    {
        await host.StartAsync();
        await host.StopAsync();
    }
    else
    {
        var runSeconds = settings.GetValue<int?>("RunSeconds");
        if (runSeconds.HasValue && (runSeconds is < 1 or > 86400))
            throw new InvalidOperationException("RunSeconds is available only in the console for at most one day.");
        using var limit = new CancellationTokenSource();
        if (runSeconds.HasValue)
            limit.CancelAfter(TimeSpan.FromSeconds(runSeconds.Value));
        using var ownerProcess = paths.PortableRoot is not null && settings.GetValue<int?>("OwnerPid") is int ownerPid
            ? Process.GetProcessById(ownerPid) : null;
        var ownerWatch = ownerProcess is null ? Task.CompletedTask : StopWhenOwnerExitsAsync(ownerProcess, limit);
        try
        {
            await host.StartAsync(limit.Token);
            await host.WaitForShutdownAsync(limit.Token);
        }
        finally
        {
            await limit.CancelAsync();
            await ownerWatch;
        }
    }

    return CollectorHost.Failed(host) ? 1 : 0;
}
catch (Exception exception)
{
    Log.Fatal("Collector stopped unexpectedly ({ErrorType})", exception.GetType().Name);
    Console.Error.WriteLine("Battery History Collector could not run. See the local collector log when available.");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task StopWhenOwnerExitsAsync(Process owner, CancellationTokenSource stop)
{
    try
    {
        await owner.WaitForExitAsync(stop.Token);
        await stop.CancelAsync();
    }
    catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
}
