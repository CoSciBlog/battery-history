namespace BatteryHistory.Application;

public sealed record StoragePaths(string Data, string Config, string Logs, string? PortableRoot = null)
{
    public string DatabaseFile => Path.Combine(Data, "battery-history.sqlite");
    public string SettingsFile => Path.Combine(Config, "settings.json");
    public string Backups => Path.Combine(PortableRoot ?? Data, "backups");
    public string Diagnostics => Path.Combine(Logs, "diagnostics");
    public string Temporary => Path.Combine(Data, "temp");

    public static StoragePaths Resolve(
        IEnumerable<string> arguments,
        bool isService = false,
        string? applicationDirectory = null,
        string? localApplicationData = null,
        string? commonApplicationData = null)
    {
        var portable = arguments.Contains("--portable", StringComparer.OrdinalIgnoreCase);
        var installed = arguments.Contains("--installed", StringComparer.OrdinalIgnoreCase);
        if (portable && (installed || isService))
        {
            throw new ArgumentException("Portable mode cannot be combined with installed mode or service hosting.", nameof(arguments));
        }

        var localRoot = Path.Combine(
            localApplicationData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BatteryHistory");
        var developmentRoot = Path.Combine(localRoot, "Development");
        var machineRoot = Path.Combine(
            commonApplicationData ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "BatteryHistory");

        if (portable)
        {
            var portableRoot = ResolvePortableRoot(arguments, applicationDirectory);
            if (string.Equals(portableRoot, Path.GetFullPath(machineRoot), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(portableRoot, Path.GetFullPath(developmentRoot), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Portable mode requires its own data directory.", nameof(applicationDirectory));
            }

            return FromRoot(portableRoot) with { PortableRoot = portableRoot };
        }

        if (!installed && !isService)
        {
            return FromRoot(developmentRoot);
        }

        return new(
            Path.Combine(machineRoot, "data"),
            Path.Combine(isService ? machineRoot : localRoot, "config"),
            Path.Combine(isService ? machineRoot : localRoot, "logs"));
    }

    public static string ResolvePortableRoot(IEnumerable<string> arguments, string? applicationDirectory = null)
    {
        const string prefix = "--portable-root=";
        var option = arguments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (option is not null && !Path.IsPathFullyQualified(option[prefix.Length..]))
            throw new ArgumentException("The portable root must be an absolute path.", nameof(arguments));
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(option is null ? applicationDirectory ?? AppContext.BaseDirectory : option[prefix.Length..]));
    }

    private static StoragePaths FromRoot(string root) =>
        new(Path.Combine(root, "data"), Path.Combine(root, "config"), Path.Combine(root, "logs"));
}
