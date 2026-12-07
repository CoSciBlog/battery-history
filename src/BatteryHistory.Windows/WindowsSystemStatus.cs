using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Management;
using System.Xml.Linq;
using BatteryHistory.Application;
using BatteryHistory.Domain;

namespace BatteryHistory.Windows;

public sealed class WindowsSystemStatus(TimeProvider clock) : ISystemStatusProvider
{
    private readonly object _gate = new();
    private (string? Id, DateTimeOffset? At, BootKind Kind, bool Unexpected)? _boot;

    public MachineStatus Read(MachinePowerState state)
    {
        lock (_gate)
        {
            var boot = _boot ??= ReadBoot();
            return new(boot.Id, boot.At, Environment.TickCount64, state, boot.Kind, boot.Unexpected);
        }
    }

    private (string? Id, DateTimeOffset? At, BootKind Kind, bool Unexpected) ReadBoot()
    {
        const string bootEvents = "*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27]]";
        using var entry = ReadLast(bootEvents);
        using var failure = ReadLast("*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41]]");
        var type = EventData(entry, "BootType");
        var kind = type switch { 0 => BootKind.Cold, 1 => BootKind.FastStartup, 2 => BootKind.Resume, _ => BootKind.Unknown };
        var start = ToUtc(entry?.TimeCreated);
        var expectedBoot = clock.GetUtcNow() - TimeSpan.FromMilliseconds(Environment.TickCount64);
        // An older event may precede hibernation; the WMI boot timestamp is an independent fallback.
        if (start is null || (start.Value - expectedBoot).Duration() > TimeSpan.FromMinutes(5) && kind != BootKind.FastStartup)
        {
            var text = WmiBatteryProvider.ReadRows(@"root\cimv2", "SELECT LastBootUpTime FROM Win32_OperatingSystem",
                CancellationToken.None).FirstOrDefault()?.GetValueOrDefault("LastBootUpTime") as string;
            start = text is null ? null : ToUtc(ManagementDateTimeConverter.ToDateTime(text));
            kind = BootKind.Unknown;
            var unexpected = start is not null && ToUtc(failure?.TimeCreated) is DateTimeOffset failed
                && (failed - start.Value).Duration() < TimeSpan.FromMinutes(5);
            return (start?.UtcTicks.ToString(CultureInfo.InvariantCulture), start, kind, unexpected);
        }

        return ($"event-{entry?.RecordId}-{start.Value.UtcTicks}", start, kind,
            ToUtc(failure?.TimeCreated) is DateTimeOffset crash && (crash - start.Value).Duration() < TimeSpan.FromMinutes(5));
    }

    internal static EventRecord? ReadLast(string query)
    {
        try
        {
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true });
            return reader.ReadEvent();
        }
        catch (Exception exception) when (exception is EventLogException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static int? EventData(EventRecord? record, string name)
    {
        if (record is null)
            return null;
        try
        {
            XNamespace ns = "http://schemas.microsoft.com/win/2004/08/events/event";
            var value = XDocument.Parse(record.ToXml()).Descendants(ns + "Data")
                .FirstOrDefault(item => item.Attribute("Name")?.Value == name)?.Value;
            if (value is not null && value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex : null;
            return int.TryParse(value, CultureInfo.InvariantCulture, out var number) ? number : null;
        }
        catch (Exception exception) when (exception is EventLogException or System.Xml.XmlException)
        {
            return null;
        }
    }

    private static DateTimeOffset? ToUtc(DateTime? time) =>
        time is DateTime value ? new DateTimeOffset(value).ToUniversalTime() : null;
}
