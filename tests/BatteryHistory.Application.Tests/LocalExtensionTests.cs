using System.Text;
using System.Xml;
using BatteryHistory.Contracts;

namespace BatteryHistory.Application.Tests;

public sealed class LocalExtensionTests
{
    [Fact]
    public void NormalizesReportWithoutInventingPowerOrConvertingRelativeCapacity()
    {
        const string xml = """
            <BatteryReport xmlns="http://schemas.microsoft.com/battery/2012">
              <ReportInformation><ScanTime>2026-10-12T10:00:00Z</ScanTime></ReportInformation>
              <Batteries><Battery><Manufacturer>Example</Manufacturer><DesignCapacity>50000</DesignCapacity>
                <FullChargeCapacity>41000</FullChargeCapacity><CycleCount>190</CycleCount></Battery></Batteries>
              <History><HistoryEntry StartDate="2026-10-11T09:00:00Z" EndDate="2026-10-12T09:00:00Z" DesignCapacity="50000"
                FullChargeCapacity="41000" ActiveDcEnergy="8600" CsDcEnergy="100" ActiveDcTime="PT2H" CsDcTime="PT10M" /></History>
              <RecentUsage><UsageEntry Timestamp="2026-10-12T09:30:00Z" Ac="0" ChargeCapacity="21000"/></RecentUsage>
              <EnergyDrains><Drain StartTimestamp="2026-10-12T09:30:00Z" EndTimestamp="2026-10-12T09:55:00Z"
                StartChargeCapacity="21000" EndChargeCapacity="19500"/></EnergyDrains>
              <RuntimeEstimates><FullChargeCapacity><ActiveRuntime>PT3H25M</ActiveRuntime></FullChargeCapacity></RuntimeEstimates>
            </BatteryReport>
            """;
        var parsed = Parse(xml);
        Assert.Equal(4, parsed.Header.Rows);
        Assert.Equal(50, Assert.Single(parsed.Header.Batteries).DesignWh);
        Assert.Equal(8.7, parsed.Readings[0].DischargedWh);
        Assert.Equal(600, parsed.Readings[0].StandbySeconds);
        Assert.Equal(19.5, parsed.Readings[2].EndWh);
        Assert.Equal(12300, parsed.Readings[3].EstimatedActiveSeconds);
        var relative = Parse(xml.Replace("<DesignCapacity>50000", "<RelativeCapacity>1</RelativeCapacity><DesignCapacity>50000", StringComparison.Ordinal));
        Assert.Null(Assert.Single(relative.Header.Batteries).DesignWh);
        Assert.Null(relative.Readings[0].DischargedWh);
        Assert.Null(relative.Readings[2].EndWh);
        Assert.Equal(12300, relative.Readings[3].EstimatedActiveSeconds);
    }

    [Fact]
    public void RejectsExternalEntitiesAndIncompatibleFormats()
    {
        Assert.Throws<XmlException>(() => Parse("""
            <!DOCTYPE report [<!ENTITY file SYSTEM "file:///untrusted.txt">]>
            <BatteryReport xmlns="http://schemas.microsoft.com/battery/2012">&file;</BatteryReport>
            """));
        Assert.Throws<InvalidDataException>(() => Parse("<html><body>Battery life</body></html>"));
        Assert.Throws<InvalidDataException>(() => Parse("<BatteryReport xmlns='http://schemas.microsoft.com/battery/2012' />"));
    }

    [Fact]
    public void TokenRotationReplacesCredentialAndStoresOnlyItsHash()
    {
        var old = LocalApiConfiguration.NewCredential();
        var current = LocalApiConfiguration.NewCredential();
        var setting = new LocalApiConfiguration(true, TokenHash: current.Hash);
        var json = System.Text.Json.JsonSerializer.Serialize(setting, CollectorProtocol.Json);
        Assert.True(setting.IsValid());
        Assert.True(setting.Authorizes(current.Token));
        Assert.False(setting.Authorizes(old.Token));
        Assert.False(setting.Authorizes(null));
        Assert.DoesNotContain(current.Token, json, StringComparison.Ordinal);
        Assert.False(new LocalApiConfiguration(true).IsValid());
    }

    private static ParsedBatteryReport Parse(string xml)
    {
        using var buffer = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return BatteryReportParser.Parse(buffer);
    }
}
