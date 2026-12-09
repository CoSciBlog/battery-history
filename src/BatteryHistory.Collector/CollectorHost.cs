using System.Security.Principal;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Persistence;
using BatteryHistory.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace BatteryHistory.Collector;

public static class CollectorHost
{
    public static IHost Build(StoragePaths paths, string instance, IConfiguration? overrides = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true, ContentRootPath = AppContext.BaseDirectory
        });
        builder.Configuration.AddJsonFile(Path.Combine(paths.Config, "collector.json"), optional: true, reloadOnChange: false);
        builder.Configuration.AddEnvironmentVariables("BATTERY_HISTORY_");
        if (overrides is not null)
        {
            builder.Configuration.AddConfiguration(overrides);
            instance = builder.Configuration["Pipe:Instance"] ?? instance;
        }
        var settings = builder.Configuration.GetSection("Recording").Get<RecordingOptions>() ?? new();
        if (!settings.IsValid())
            throw new InvalidOperationException("Recording settings are outside supported limits.");

        using var identity = WindowsIdentity.GetCurrent();
        var owner = identity.User ?? throw new InvalidOperationException("The collector account has no user SID.");
        _ = CollectorPipe.Name(owner, instance);

        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IBatteryProvider, WindowsBatteryProvider>();
        builder.Services.AddSingleton<ISystemStatusProvider, WindowsSystemStatus>();
        builder.Services.AddSingleton<IPowerEvents, WindowsPowerEvents>();
        builder.Services.AddSingleton<CollectorRuntime>();
        builder.Services.AddSingleton<RecordingControl>();
        builder.Services.AddSingleton(new PipeEndpoint(instance, owner));
        builder.Services.AddBatteryHistoryDatabase();
        builder.Services.AddSingleton<IDesktopHistory>(provider => (IDesktopHistory)provider.GetRequiredService<IHistoryStore>());
        builder.Services.AddSingleton<IHardwareHistory>(provider => (IHardwareHistory)provider.GetRequiredService<IHistoryStore>());
        builder.Services.AddSingleton<IEnergyAnalysisStore>(provider => (IEnergyAnalysisStore)provider.GetRequiredService<IHistoryStore>());
        builder.Services.AddSingleton<IReportArchive>(provider => (IReportArchive)provider.GetRequiredService<IHistoryStore>());
        builder.Services.AddSingleton<ReportImportStaging>();
        builder.Services.AddSingleton<DatabaseBackups>();
        foreach (var provider in new[] { HardwareProvider.Cpu, HardwareProvider.Gpu, HardwareProvider.Vram, HardwareProvider.Disk })
            builder.Services.AddSingleton<IHardwareProvider>(_ => new WindowsHardwareCounters(provider));
        foreach (var provider in new[] { HardwareProvider.Ram, HardwareProvider.Wifi, HardwareProvider.Wwan, HardwareProvider.Ethernet,
            HardwareProvider.Power, HardwareProvider.Sensors, HardwareProvider.Usb })
            builder.Services.AddSingleton<IHardwareProvider>(_ => new WindowsSystemProviders(provider));
        builder.Services.AddSerilog(Log.Logger);
        builder.Services.AddHostedService<CollectorWorker>();
        builder.Services.AddSingleton<HardwareCollector>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<HardwareCollector>());
        builder.Services.AddSingleton<EnergyQueries>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<EnergyQueries>());
        builder.Services.AddHostedService<PipeServer>();
        builder.Services.AddHostedService<HistoryExportServer>();

        return builder.Build();
    }

    public static bool Failed(IHost host) => host.Services.GetRequiredService<CollectorRuntime>().FatalError;

    public static void MarkSystemShutdown(IHost host) => host.Services.GetRequiredService<CollectorRuntime>().SystemShutdown = true;
}
