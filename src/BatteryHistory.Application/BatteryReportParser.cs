using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public static class BatteryReportParser
{
    public const int MaximumBytes = 16 * 1024 * 1024;
    public const int MaximumRows = 10_000;
    private static readonly XNamespace Format = "http://schemas.microsoft.com/battery/2012";

    public static ParsedBatteryReport Parse(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var buffer = new MemoryStream();
        var bytes = new byte[32768];
        int read;
        while ((read = input.Read(bytes, 0, bytes.Length)) > 0)
        {
            if (buffer.Length + read > MaximumBytes)
                throw new InvalidDataException("Battery report exceeds the import limit.");
            buffer.Write(bytes, 0, read);
        }
        buffer.Position = 0;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaximumBytes,
            MaxCharactersFromEntities = 1, IgnoreComments = true, IgnoreProcessingInstructions = true
        };
        using (var preflight = XmlReader.Create(buffer, settings))
        {
            while (preflight.Read())
            {
                if (preflight.Depth > 32)
                    throw new InvalidDataException("Battery report uses too many nested elements.");
            }
        }
        buffer.Position = 0;
        using var reader = XmlReader.Create(buffer, settings);
        var report = XDocument.Load(reader).Root;
        if (report is null || report.Name != Format + "BatteryReport")
            throw new InvalidDataException("Expected a Windows powercfg battery report in the 2012 XML namespace.");
        var packs = Children(report, "Batteries", "Battery").Take(32).Select(item =>
        {
            var relative = Value(item, "RelativeCapacity") is "1" or "true" or "True";
            return new ReportBattery(Label(Value(item, "Manufacturer")), Label(Value(item, "Chemistry")), relative,
                relative ? null : Mwh(Value(item, "DesignCapacity")), relative ? null : Mwh(Value(item, "FullChargeCapacity")),
                Cycles(Value(item, "CycleCount")));
        }).ToArray();
        var absolute = packs.Length == 0 || !packs.Any(item => item.Relative);
        var generated = Timestamp(Value(report.Element(Format + "ReportInformation"), "ScanTime"));
        var result = new List<ReportReading>();
        var skipped = 0;
        foreach (var item in Children(report, "History", "HistoryEntry"))
        {
            var start = Time(item, "StartDate");
            var end = Time(item, "EndDate");
            Append(new(ReportEntryKind.CapacityHistory, start, end, Capacity(item, "DesignCapacity"),
                Capacity(item, "FullChargeCapacity"), null, null, Add(Capacity(item, "ActiveDcEnergy"), Capacity(item, "CsDcEnergy")),
                null, null, Add(Seconds(Attr(item, "ActiveAcTime")), Seconds(Attr(item, "ActiveDcTime"))),
                Add(Seconds(Attr(item, "CsAcTime")), Seconds(Attr(item, "CsDcTime"))),
                Seconds(Attr(item, "EstimatedFullChargeActiveTime")), Seconds(Attr(item, "EstimatedFullChargeCsTime"))));
        }

        foreach (var item in Children(report, "RecentUsage", "UsageEntry"))
        {
            Append(new(ReportEntryKind.RecentUsage, Time(item, "Timestamp"), null, null, Capacity(item, "FullChargeCapacity"),
                Capacity(item, "ChargeCapacity"), null, Capacity(item, "Discharge"), Attr(item, "Ac") switch
                { "0" => false, "1" => true, _ => null }, Label(Attr(item, "EntryType")), null, null, null, null));
        }

        foreach (var item in Children(report, "EnergyDrains", "Drain"))
        {
            Append(new(ReportEntryKind.EnergyInterval, Time(item, "StartTimestamp"), Time(item, "EndTimestamp"), null,
                Capacity(item, "StartFullChargeCapacity"), Capacity(item, "StartChargeCapacity"), Capacity(item, "EndChargeCapacity"),
                null, null, null, null, null, null, null));
        }

        var estimates = report.Element(Format + "RuntimeEstimates");
        foreach (var item in estimates?.Elements().Where(item => item.Name == Format + "DesignCapacity"
            || item.Name == Format + "FullChargeCapacity") ?? [])
        {
            var design = item.Name.LocalName == "DesignCapacity";
            var capacity = absolute ? Mwh(Value(item, "Capacity")) : null;
            Append(new(ReportEntryKind.RuntimeEstimate, null, null, design ? capacity : null, design ? null : capacity,
                null, null, null, null, item.Name.LocalName, null, null, Seconds(Value(item, "ActiveRuntime")),
                Seconds(Value(item, "ConnectedStandbyRuntime"))));
        }
        if (packs.Length == 0 && result.Count == 0)
            throw new InvalidDataException("Battery report has no supported observations.");
        return new(new(generated, packs, result.Count, skipped), [.. result]);

        double? Capacity(XElement element, string key) => absolute ? Mwh(Attr(element, key)) : null;
        void Append(ReportReading row)
        {
            if (result.Count < MaximumRows && Valid(row))
                result.Add(row);
            else
                skipped++;
        }
    }

    public static bool Valid(BatteryReportHeader? header) =>
        header is not null && header.Rows is >= 0 and <= MaximumRows && header.Skipped >= 0 && ValidTime(header.Generated) &&
        header.Batteries is { Length: <= 32 } && header.Batteries.All(pack => pack is not null &&
            ValidLabel(pack.Manufacturer) && ValidLabel(pack.Chemistry) && CapacityValid(pack.DesignWh) &&
            CapacityValid(pack.FullWh) && pack.Cycles is null or (>= 0 and <= 1_000_000) &&
            (!pack.Relative || pack.DesignWh is null && pack.FullWh is null));

    public static bool Valid(ReportReading? row) => row is not null && Enum.IsDefined(row.Kind) &&
        (row.Kind == ReportEntryKind.RuntimeEstimate || row.Start.HasValue) && ValidTime(row.Start) && ValidTime(row.End) &&
        (!row.Start.HasValue || !row.End.HasValue || row.End >= row.Start) && ValidLabel(row.State) &&
        CapacityValid(row.DesignWh) && CapacityValid(row.FullWh) && CapacityValid(row.StartWh) && CapacityValid(row.EndWh) &&
        CapacityValid(row.DischargedWh) && ValidSeconds(row.ActiveSeconds) && ValidSeconds(row.StandbySeconds) &&
        ValidSeconds(row.EstimatedActiveSeconds) && ValidSeconds(row.EstimatedStandbySeconds);

    public static string Fingerprint(BatteryReportHeader header, IReadOnlyList<ReportReading> readings) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { header.Batteries, Entries = readings }, CollectorProtocol.Json)));

    private static IEnumerable<XElement> Children(XElement root, string parent, string child) =>
        root.Element(Format + parent)?.Elements(Format + child) ?? [];

    private static string? Attr(XElement item, string key) => (string?)item.Attribute(key);
    private static string? Value(XElement? item, string key) => (string?)item?.Element(Format + key);
    private static DateTimeOffset? Time(XElement item, string key) => Timestamp(Attr(item, key));

    private static DateTimeOffset? Timestamp(string? text) => text is { Length: >= 10 and <= 60 } &&
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value) &&
        ValidTime(value) ? value.ToUniversalTime() : null;

    private static bool ValidTime(DateTimeOffset? value) => value is null || value >= DateTimeOffset.UnixEpoch &&
        value < new DateTimeOffset(2200, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static double? Mwh(string? value) => value is { Length: <= 12 } &&
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var quantity) && quantity <= 100_000_000
        ? quantity / 1000d : null;

    private static double? Seconds(string? value)
    {
        if (value is not { Length: > 1 and <= 32 } || value[0] != 'P')
            return null;
        try
        {
            var seconds = XmlConvert.ToTimeSpan(value).TotalSeconds;
            return ValidSeconds(seconds) ? seconds : null;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException) { return null; }
    }

    private static int? Cycles(string? value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var cycles)
        && cycles <= 1_000_000 ? cycles : null;
    private static double? Add(double? a, double? b) => a.HasValue || b.HasValue ? a.GetValueOrDefault() + b.GetValueOrDefault() : null;
    private static bool CapacityValid(double? value) => value is null or (>= 0 and <= 100_000);
    private static bool ValidSeconds(double? value) => value is null or (>= 0 and <= 315_576_000);
    private static bool ValidLabel(string? value) => value is null || value.Length <= 100 && !value.Any(char.IsControl);
    private static string? Label(string? value) => string.IsNullOrWhiteSpace(value) || !ValidLabel(value) ? null : value.Trim();
}
