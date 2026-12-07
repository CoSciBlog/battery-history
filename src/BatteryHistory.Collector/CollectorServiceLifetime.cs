using BatteryHistory.Domain;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BatteryHistory.Collector;

internal sealed class CollectorServiceLifetime(IHostEnvironment environment, IHostApplicationLifetime application,
    ILoggerFactory logs, IOptions<HostOptions> hostOptions, IOptions<WindowsServiceLifetimeOptions> serviceOptions,
    CollectorRuntime runtime) : WindowsServiceLifetime(environment, application, logs, hostOptions, serviceOptions), IHostLifetime
{
    Task IHostLifetime.StopAsync(CancellationToken cancellationToken)
    {
        if (runtime.FatalError)
            ExitCode = 1064; // ERROR_EXCEPTION_IN_SERVICE
        return base.StopAsync(cancellationToken);
    }

    protected override void OnShutdown()
    {
        runtime.SystemShutdown = true;
        runtime.Signals.Writer.TryWrite(PowerEvent.Shutdown);
        base.OnShutdown();
    }
}
