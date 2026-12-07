using System.Diagnostics;
using System.Security.Principal;
using BatteryHistory.Application;
using BatteryHistory.Collector;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;
using BatteryHistory.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;

if (args.FirstOrDefault() == "--manage-service")
    return ServiceDeployment.Run(args);

var isService = WindowsServiceHelpers.IsWindowsService();
try
{
    var checkHost = args.Contains("--check-host", StringComparer.OrdinalIgnoreCase);
    var hostArguments = args.Where(argument =>
        !string.Equals(argument, "--portable", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(argument, "--installed", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(argument, "--check-host", StringComparison.OrdinalIgnoreCase)).ToArray();
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        Args = hostArguments, ContentRootPath = AppContext.BaseDirectory, DisableDefaults = isService
    });
    var paths = StoragePaths.Resolve(args, isService);
    if (args is ["--purge-history", var scope, "--confirm", ..])
    {
        if (isService)
            throw new InvalidOperationException("Run maintenance from the console after stopping the Collector.");
        var packagedRoot = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))?.FullName;
        if (packagedRoot is not null && File.Exists(Path.Combine(packagedRoot, "BatteryHistory.portable")))
            paths = StoragePaths.Resolve(["--portable"], applicationDirectory: packagedRoot);
        new SqliteDatabase(paths.DatabaseFile).PurgeHistory(scope);
        return 0;
    }
    if (builder.Configuration["StorageRoot"] is { Length: > 0 } overrideRoot)
    {
        if (isService || paths.PortableRoot is not null || args.Contains("--installed", StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("StorageRoot is available only in the console development mode.");
        var root = Path.GetFullPath(overrideRoot);
        paths = new(Path.Combine(root, "data"), Path.Combine(root, "config"), Path.Combine(root, "logs"));
    }

    builder.Configuration.AddJsonFile(Path.Combine(paths.Config, "collector.json"), optional: true, reloadOnChange: false);
    if (!isService)
        builder.Configuration.AddEnvironmentVariables("BATTERY_HISTORY_");
    builder.Configuration.AddCommandLine(hostArguments);
    Log.Logger = LocalLogging.Create(paths.Logs, "collector");
    var settings = builder.Configuration.GetSection("Recording").Get<RecordingOptions>() ?? new();
    if (!settings.IsValid())
        throw new InvalidOperationException("Recording settings are outside supported limits.");

    using var identity = WindowsIdentity.GetCurrent();
    var owner = identity.User ?? throw new InvalidOperationException("The collector account has no user SID.");
    var clientSid = builder.Configuration["Pipe:ClientSid"];
    if (isService && string.IsNullOrWhiteSpace(clientSid))
        throw new InvalidOperationException("A Windows service needs an explicitly configured local operator SID.");
    var client = isService ? new SecurityIdentifier(clientSid!) : owner;
    var instance = builder.Configuration["Pipe:Instance"] ?? (isService ? "installed" : CollectorPipe.DefaultInstance(args));
    _ = CollectorPipe.Name(client, instance);

    builder.Services.AddSingleton(paths);
    builder.Services.AddSingleton(settings);
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<IBatteryProvider, WindowsBatteryProvider>();
    builder.Services.AddSingleton<ISystemStatusProvider, WindowsSystemStatus>();
    builder.Services.AddSingleton<IPowerEvents, WindowsPowerEvents>();
    builder.Services.AddSingleton<CollectorRuntime>();
    builder.Services.AddSingleton<RecordingControl>();
    builder.Services.AddSingleton(new PipeEndpoint(instance, client, owner));
    builder.Services.AddBatteryHistoryDatabase();
    builder.Services.AddSingleton<IDesktopHistory>(provider => (IDesktopHistory)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<IHardwareHistory>(provider => (IHardwareHistory)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<IApplicationHistory>(provider => (IApplicationHistory)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<IEnergyAnalysisStore>(provider => (IEnergyAnalysisStore)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<IBenchmarkStore>(provider => (IBenchmarkStore)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<IReportArchive>(provider => (IReportArchive)provider.GetRequiredService<IHistoryStore>());
    builder.Services.AddSingleton<ReportImportStaging>();
    builder.Services.AddSingleton<DatabaseBackups>();
    foreach (var provider in new[] { HardwareProvider.Cpu, HardwareProvider.Gpu, HardwareProvider.Vram, HardwareProvider.Disk })
        builder.Services.AddSingleton<IHardwareProvider>(_ => new WindowsHardwareCounters(provider));
    foreach (var provider in new[] { HardwareProvider.Ram, HardwareProvider.Wifi, HardwareProvider.Wwan, HardwareProvider.Ethernet,
        HardwareProvider.Power, HardwareProvider.Sensors, HardwareProvider.Usb })
        builder.Services.AddSingleton<IHardwareProvider>(_ => new WindowsSystemProviders(provider));
    builder.Services.AddSerilog();
    builder.Services.AddWindowsService(options => options.ServiceName = "Battery History Collector");
    if (isService)
        builder.Services.AddSingleton<IHostLifetime, CollectorServiceLifetime>();
    builder.Services.AddHostedService<CollectorWorker>();
    builder.Services.AddSingleton<HardwareCollector>();
    builder.Services.AddHostedService(provider => provider.GetRequiredService<HardwareCollector>());
    builder.Services.AddSingleton<EnergyQueries>();
    builder.Services.AddHostedService(provider => provider.GetRequiredService<EnergyQueries>());
    builder.Services.AddSingleton<BenchmarkCoordinator>();
    builder.Services.AddHostedService(provider => provider.GetRequiredService<BenchmarkCoordinator>());
    builder.Services.AddHostedService<PipeServer>();

    using var host = builder.Build();
    var runtime = host.Services.GetRequiredService<CollectorRuntime>();
    if (checkHost)
    {
        await host.StartAsync();
        await host.StopAsync();
    }
    else
    {
        var runSeconds = builder.Configuration.GetValue<int?>("RunSeconds");
        if (runSeconds.HasValue && (isService || runSeconds is < 1 or > 86400))
            throw new InvalidOperationException("RunSeconds is available only in the console for at most one day.");
        using var limit = new CancellationTokenSource();
        if (runSeconds.HasValue)
            limit.CancelAfter(TimeSpan.FromSeconds(runSeconds.Value));
        using var ownerProcess = paths.PortableRoot is not null && builder.Configuration.GetValue<int?>("OwnerPid") is int ownerPid
            ? Process.GetProcessById(ownerPid) : null;
        var ownerWatch = ownerProcess is null ? Task.CompletedTask : StopWhenOwnerExitsAsync(ownerProcess, limit);
        try { await host.RunAsync(limit.Token); }
        finally
        {
            await limit.CancelAsync();
            await ownerWatch;
        }
    }

    return runtime.FatalError ? 1 : 0;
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
