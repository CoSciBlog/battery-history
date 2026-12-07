using System.ComponentModel;
using System.Diagnostics;
using BatteryHistory.Application;
using Serilog;

namespace BatteryHistory.Desktop;

public sealed class LocalCompanions : IDisposable
{
    private readonly string _instance;
    private readonly bool _installed;
    private FileStream? _portableLease;
    private Process? _collector;
    private Process? _api;
    private Task<string?>? _readiness;
    private bool _missingApi;
    public StoragePaths Paths { get; }

    internal LocalCompanions(StoragePaths paths, string instance, bool installed)
    {
        Paths = paths;
        _instance = instance;
        _installed = installed;
    }

    public string ApiConfigPath => Path.Combine(Paths.Config, "local-api.json");

    internal bool ClaimPortable()
    {
        if (Paths.PortableRoot is null)
            return true;
        foreach (var directory in new[] { Paths.Data, Paths.Config, Paths.Logs, Paths.Backups })
            Directory.CreateDirectory(directory);
        try
        {
            _portableLease = File.Open(Path.Combine(Paths.Config, "desktop.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException exception) when ((exception.HResult & 0xFFFF) == 32)
        {
            return false;
        }
    }

    internal void StartCollector()
    {
        if (Paths.PortableRoot is not { } root)
            return;
        var executable = Path.Combine(root, "Collector", "BatteryHistory.Collector.exe");
        _collector = Start(executable, false, "--portable", "--portable-root=" + root,
            "--Pipe:Instance=" + _instance, "--OwnerPid=" + Environment.ProcessId);
        if (_collector is null)
            Log.Warning("Portable collector executable could not be started");
    }

    internal string ApiStatus => _missingApi ? "ApiUnavailable" : _api is null ? "ApiOff" :
        _api.HasExited ? "ApiUnavailable" : _readiness is { IsCompletedSuccessfully: true, Result: "ready" } ? "ApiReady" : "ApiStarting";

    internal void ApplyApi(LocalApiConfiguration config)
    {
        StopApi();
        if (!config.Enabled)
            return;
        var executable = Path.Combine(AppContext.BaseDirectory, "LocalApi", "BatteryHistory.LocalApi.exe");
        if (!File.Exists(executable) && !_installed && Paths.PortableRoot is null)
        {
            var output = new DirectoryInfo(AppContext.BaseDirectory);
            if (output.Parent?.Parent?.Parent?.Parent is { Name: "bin", Parent.Parent: { } source } &&
                output.Parent.Parent.Parent is { } architecture)
            {
                executable = Path.Combine(source.FullName, "BatteryHistory.LocalApi", "bin", architecture.Name,
                    output.Parent.Parent.Name, output.Parent.Name, output.Name, "BatteryHistory.LocalApi.exe");
            }
        }
        var arguments = new List<string> { "--config", ApiConfigPath, "--instance", _instance,
            "--owner-pid", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        if (_installed)
            arguments.Add("--installed");
        _api = Start(executable, true, [.. arguments]);
        _missingApi = _api is null;
        _readiness = _api?.StandardOutput.ReadLineAsync();
    }

    private static Process? Start(string file, bool captureOutput, params string[] arguments)
    {
        if (!File.Exists(file))
            return null;
        var start = new ProcessStartInfo(file)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = captureOutput,
            WorkingDirectory = Path.GetDirectoryName(file)!
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        try { return Process.Start(start); }
        catch (Win32Exception error)
        {
            Log.Warning("Local companion could not start ({Code})", error.NativeErrorCode);
            return null;
        }
    }

    private void StopApi()
    {
        if (_api is not null)
        {
            try
            {
                if (!_api.HasExited)
                {
                    _api.Kill();
                    _api.WaitForExit(1500);
                }
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception exception) { Log.Warning("Could not stop local API ({Code})", exception.NativeErrorCode); }
            _api.Dispose();
            _api = null;
        }
        _readiness = null;
        _missingApi = false;
    }

    public void Dispose()
    {
        StopApi();
        _collector?.Dispose();
        _portableLease?.Dispose();
    }
}
