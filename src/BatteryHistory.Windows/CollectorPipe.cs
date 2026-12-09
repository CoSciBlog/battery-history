using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using BatteryHistory.Application;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

public static partial class CollectorPipe
{
    public static string DefaultInstance(IEnumerable<string> args) =>
        args.Contains("--installed", StringComparer.OrdinalIgnoreCase) ? "installed"
        : args.Contains("--portable", StringComparer.OrdinalIgnoreCase)
            ? "portable-" + BatteryNormalization.HashId("portable", StoragePaths.ResolvePortableRoot(args).ToUpperInvariant())[..20]
            : "development";

    public static string Name(SecurityIdentifier client, string instance)
    {
        if (instance.Length is < 1 or > 32 || instance.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
            throw new ArgumentException("Invalid collector pipe instance.", nameof(instance));
        return BatteryNormalization.HashId("BatteryHistory-v1", client.Value + "|" + instance.ToUpperInvariant());
    }

    public static PipeSecurity Security(SecurityIdentifier owner, SecurityIdentifier client)
    {
        var acl = new PipeSecurity();
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        acl.SetOwner(owner);
        acl.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl,
            AccessControlType.Deny));
        acl.AddAccessRule(new(owner, PipeAccessRights.FullControl, AccessControlType.Allow));
        if (!owner.Equals(client))
            acl.AddAccessRule(new(client, PipeAccessRights.ReadData | PipeAccessRights.WriteData |
                PipeAccessRights.ReadPermissions | PipeAccessRights.Synchronize, AccessControlType.Allow));
        return acl;
    }

    public static bool MayRead(SecurityIdentifier? actual, SecurityIdentifier expected, bool network) =>
        !network && actual is not null && expected.Equals(actual);

    public static bool MayRead(NamedPipeServerStream pipe, SecurityIdentifier expected)
    {
        var allowed = false;
        pipe.RunAsClient(() =>
        {
            using var identity = WindowsIdentity.GetCurrent(ifImpersonating: true);
            var network = identity?.Groups?.Any(group =>
                group is SecurityIdentifier sid && sid.IsWellKnown(WellKnownSidType.NetworkSid)) == true;
            allowed = MayRead(identity?.User, expected, network);
        });
        return allowed;
    }

    public static string ExportName(SecurityIdentifier owner, string instance) => Name(owner, instance) + "-export";

    public static int? GetLocalClientSession(NamedPipeServerStream stream) =>
        GetNamedPipeClientSessionId(stream.SafePipeHandle, out var session) && session <= int.MaxValue ? (int)session : null;

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out uint session);
}
