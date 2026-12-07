using BatteryHistory.Diagnostics;

if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("Battery History Diagnostics requires Windows.");
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    cancellation.Cancel();
};
try
{
    return await DiagnosticsCommand.RunAsync(args, cancellation.Token);
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    return 130;
}
