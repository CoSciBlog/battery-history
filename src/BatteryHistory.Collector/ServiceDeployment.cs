using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32;

namespace BatteryHistory.Collector;

internal static class ServiceDeployment
{
    internal const string Name = "Battery History Collector";
    private const string LocalService = "NT AUTHORITY\\LocalService";
    private const string OperatorArgument = " --Pipe:ClientSid=";
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    internal static int Run(string[] arguments)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(identity).IsInRole(Administrators))
                throw new UnauthorizedAccessException("Service deployment requires administrator rights.");
            if (arguments is not (["--manage-service", "stop"] or ["--manage-service", "remove"] or ["--manage-service", "configure", _]))
                throw new ArgumentException("Invalid service deployment operation.");

            var exe = TrustedExecutable();
            using var registry = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name);
            var expected = $"\"{exe}\"{OperatorArgument}";
            if (registry is not null && (registry.GetValue("ImagePath") is not string registered ||
                !registered.StartsWith(expected, StringComparison.OrdinalIgnoreCase) ||
                !ValidOperator(registered[expected.Length..]) ||
                !string.Equals(registry.GetValue("ObjectName") as string, LocalService, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("The existing registration belongs to another installation.");

            if (arguments[1] is "stop" or "remove")
            {
                if (registry is null)
                    return 0;
                using var service = new ServiceController(Name);
                if (service.Status != ServiceControllerStatus.Stopped)
                {
                    if (service.Status != ServiceControllerStatus.StopPending)
                        service.Stop();
                    service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                }
                if (arguments[1] == "remove")
                    RunSc("delete", Name);
                return 0;
            }

            var account = new SecurityIdentifier(arguments[2]);
            if (!account.IsAccountSid())
                throw new ArgumentException("Specify the SID of the intended Windows user.");
            _ = account.Translate(typeof(NTAccount));
            if (registry is not null)
            {
                using var service = new ServiceController(Name);
                if (service.Status != ServiceControllerStatus.Stopped)
                    throw new InvalidOperationException("Stop the Collector before changing its registration.");
            }
            ProtectStorage();
            RunSc(registry is null ? "create" : "config", Name, "binPath=", expected + account.Value,
                "start=", "auto", "obj=", LocalService);
            try
            {
                RunSc("failure", Name, "reset=", "86400", "actions=", "restart/5000/restart/15000/restart/60000");
                RunSc("failureflag", Name, "1");
                using var service = new ServiceController(Name);
                service.Start();
                service.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
            }
            catch
            {
                if (registry is null)
                    RunSc("delete", Name);
                throw;
            }
            return 0;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static bool ValidOperator(string value)
    {
        try { return new SecurityIdentifier(value).IsAccountSid(); }
        catch (ArgumentException) { return false; }
    }

    private static string TrustedExecutable()
    {
        var path = Environment.ProcessPath ?? throw new InvalidOperationException("Missing executable path.");
        if (!Path.GetFileName(path).Equals("BatteryHistory.Collector.exe", StringComparison.OrdinalIgnoreCase) ||
            !new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
                .Select(Environment.GetFolderPath).Where(root => root.Length > 0).Any(root =>
                    string.Equals(path, Path.Combine(root, "Battery History", "Collector", "BatteryHistory.Collector.exe"),
                        StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Install the Collector under administrator-managed Program Files.");
        for (var current = path; current is not null; current = Path.GetDirectoryName(current))
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The service executable path traverses a reparse point.");
        return path;
    }

    private static void ProtectStorage()
    {
        var root = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BatteryHistory"));
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        acl.SetOwner(Administrators);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        foreach (var (account, rights) in new[]
        {
            (Administrators, FileSystemRights.FullControl), (system, FileSystemRights.FullControl),
            (new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null), FileSystemRights.Modify)
        })
            acl.AddAccessRule(new FileSystemAccessRule(account, rights, inherit, PropagationFlags.None, AccessControlType.Allow));
        if (!root.Exists)
        {
            root.Create(acl);
            return;
        }
        if ((root.Attributes & FileAttributes.ReparsePoint) != 0 ||
            root.GetAccessControl().GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner ||
            !(owner.Equals(Administrators) || owner.Equals(system)))
            throw new UnauthorizedAccessException("Existing service data must be administrator-owned and use a regular directory.");
        root.SetAccessControl(acl);
    }

    private static void RunSc(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"))
        { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var child = Process.Start(start) ?? throw new InvalidOperationException("Could not start Service Control.");
        if (!child.WaitForExit(30000) || child.ExitCode != 0)
            throw new InvalidOperationException("Service Control failed.");
    }
}
