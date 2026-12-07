using System.Text.Json;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using BatteryHistory.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Serilog;

namespace BatteryHistory.Desktop;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "WinUI window close and startup failure own process shutdown.")]
public partial class App : Microsoft.UI.Xaml.Application
{
    private ServiceProvider? _services;
    private Window? _window;
    private LocalCompanions? _companions;

    public App()
    {
        UnhandledException += (_, args) =>
            Log.Fatal("Unhandled desktop error ({ErrorType})", args.Exception.GetType().Name);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var arguments = Environment.GetCommandLineArgs().Skip(1).ToArray();
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "BatteryHistory.portable")) && !arguments.Contains("--portable"))
            arguments = [.. arguments, "--portable"];
        try
        {
            var paths = StoragePaths.Resolve(arguments);
            if (Value(arguments, "--storage-root") is { } storage && !arguments.Contains("--installed") && paths.PortableRoot is null)
            {
                var root = Path.GetFullPath(storage);
                paths = new(Path.Combine(root, "data"), Path.Combine(root, "config"), Path.Combine(root, "logs"));
            }
            var instance = Value(arguments, "--instance") ?? CollectorPipe.DefaultInstance(arguments);
            var installed = arguments.Contains("--installed", StringComparer.OrdinalIgnoreCase);
            _companions = new LocalCompanions(paths, instance, installed);
            bool claimed;
            try { claimed = _companions.ClaimPortable(); }
            catch (Exception exception) when (paths.PortableRoot is not null && exception is IOException or UnauthorizedAccessException)
            {
                var german = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
                NotificationArea.ShowStartupError("Battery History", german
                    ? "Battery History benötigt Schreibzugriff auf den portablen Ordner. Kopiere den vollständigen Ordner an einen beschreibbaren Ort."
                    : "Battery History requires write access to its portable folder. Copy the full folder to a writable location.");
                Environment.ExitCode = 1;
                ShutDown();
                Exit();
                return;
            }
            if ((arguments.Contains("--session-agent") && paths.PortableRoot is not null) || !claimed)
            {
                ShutDown();
                Exit();
                return;
            }
            Log.Logger = LocalLogging.Create(paths.Logs, "desktop");

            var preferenceStore = new DesktopPreferenceStore(Path.Combine(paths.Config, "desktop.json"));
            var settings = LoadSettings(paths, preferenceStore);
            if (arguments.Contains("--german"))
                settings = settings with { Language = "de-DE" };
            else if (arguments.Contains("--english"))
                settings = settings with { Language = "en-US" };
            _services = new ServiceCollection()
                .AddSingleton(settings)
                .AddSingleton(preferenceStore)
                .AddSingleton(new DesktopAutostart(arguments))
                .AddSingleton(new CollectorPipeClient(instance, installed))
                .AddSingleton(_companions)
                .AddSingleton<ShellViewModel>()
                .AddSingleton<UserSessionAgent>()
                .AddSingleton<MainWindow>()
                .BuildServiceProvider(validateScopes: true);

            if (arguments.Contains("--session-agent", StringComparer.Ordinal))
            {
                if (!_services.GetRequiredService<UserSessionAgent>().Start(
                    Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread(), instance))
                {
                    ShutDown();
                    Exit();
                }
                return;
            }

            var window = _services.GetRequiredService<MainWindow>();
            _window = window;
            window.Closed += (_, _) => ShutDown();
            _companions.StartCollector();
            try { _companions.ApplyApi(LocalApiConfiguration.Read(_companions.ApiConfigPath)); }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Log.Warning("Local API configuration could not be read ({ErrorType})", exception.GetType().Name);
            }
            window.Start();
            if (!arguments.Contains("--smoke-test", StringComparer.Ordinal))
                _services.GetRequiredService<UserSessionAgent>().Start(window.DispatcherQueue, instance,
                    WinRT.Interop.WindowNative.GetWindowHandle(window));

            if (arguments.Contains("--smoke-test", StringComparer.Ordinal))
            {
                window.DispatcherQueue.TryEnqueue(() => _ = window.RunSmokeTestAsync(arguments.Contains("--verify-collector")));
            }
        }
        catch (Exception exception)
        {
            Log.Fatal("Desktop startup failed ({ErrorType})", exception.GetType().Name);
            ShutDown();
            throw;
        }
    }

    private static DesktopPreferences LoadSettings(StoragePaths paths, DesktopPreferenceStore preferences)
    {
        try
        {
            return preferences.Load(new DesktopPreferences { Theme = ApplicationSettings.Load(paths.SettingsFile).Theme });
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warning("Could not read settings ({ErrorType}); using defaults", exception.GetType().Name);
            return new();
        }
    }

    private void ShutDown()
    {
        _services?.Dispose();
        _services = null;
        _companions?.Dispose();
        _companions = null;
        _window = null;
        Log.CloseAndFlush();
    }

    private static string? Value(string[] arguments, string option) =>
        Array.FindIndex(arguments, value => string.Equals(option, value, StringComparison.OrdinalIgnoreCase)) is var index
        && index >= 0 && index < arguments.Length - 1 ? arguments[index + 1] : null;
}
