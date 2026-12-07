using System.Diagnostics;
using System.Net;
using BatteryHistory.Application;
using BatteryHistory.LocalApi;
using BatteryHistory.Windows;
using Microsoft.AspNetCore.Server.Kestrel.Core;

try
{
    var configPath = Argument("--config") ?? Path.Combine(StoragePaths.Resolve(args).Config, "local-api.json");
    var config = LocalApiConfiguration.Read(configPath);
    if (!config.Enabled)
        return 0;
    var installed = args.Contains("--installed", StringComparer.OrdinalIgnoreCase);
    var client = new CollectorPipeClient(Argument("--instance") ?? CollectorPipe.DefaultInstance(args), installed);

    var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
    {
        Args = ["--preventHostingStartup=true"], ContentRootPath = AppContext.BaseDirectory,
        ApplicationName = typeof(LocalEndpoints).Assembly.GetName().Name
    });
    builder.Configuration.Sources.Clear();
    builder.Logging.ClearProviders();
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.AddServerHeader = false;
        options.Listen(IPAddress.Loopback, config.Port, listener => listener.Protocols = HttpProtocols.Http1);
        options.Limits.MaxConcurrentConnections = 12;
        options.Limits.MaxRequestBodySize = 0;
        options.Limits.MaxRequestHeadersTotalSize = 8192;
        options.Limits.MaxRequestLineSize = 2048;
        options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(4);
        options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10);
    });

    await using var api = builder.Build();
    using var concurrent = new SemaphoreSlim(4);
    LocalEndpoints.Map(api, client, config, concurrent);
    using var owner = Argument("--owner-pid") is { } raw && int.TryParse(raw, out var ownerId) && ownerId > 0
        ? Process.GetProcessById(ownerId) : null;
    using var stop = new CancellationTokenSource();
    if (owner is not null)
        _ = StopWhenOwnerExitsAsync(owner, stop);
    await api.StartAsync(stop.Token).ConfigureAwait(false);
    Console.WriteLine("ready");
    await api.WaitForShutdownAsync(stop.Token).ConfigureAwait(false);
    return 0;
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
    InvalidOperationException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine("Battery History Local API unavailable (" + exception.GetType().Name + ").");
    return 1;
}

string? Argument(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index < args.Length - 1 ? args[index + 1] : null;
}

static async Task StopWhenOwnerExitsAsync(Process owner, CancellationTokenSource stop)
{
    try
    {
        await owner.WaitForExitAsync(stop.Token).ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
    }
    catch (OperationCanceledException) { }
    catch (InvalidOperationException) { }
}
