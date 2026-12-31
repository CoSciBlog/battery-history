using System.Buffers.Binary;
using System.Text;
using BatteryHistory.Contracts;
using BatteryHistory.Windows;

namespace BatteryHistory.Windows.Tests;

public sealed class HardwareSourceTests
{
    [Fact]
    public void ReadsOnlyTheNamedCpuPackageFromEitherEnergyMeterLayout()
    {
        var package = Encoding.Unicode.GetBytes("RAPL_Package0_PKG\0");
        var platform = Encoding.Unicode.GetBytes("Psys\0");
        var v1 = new byte[72 + package.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(v1.AsSpan(70), (ushort)package.Length);
        package.CopyTo(v1, 72);
        Assert.Equal((0, 1), WindowsEnergyMeter.FindChannel(1, v1, WindowsEnergyMeter.IsPackage));
        v1[0] = 1;
        Assert.Null(WindowsEnergyMeter.FindChannel(1, v1, WindowsEnergyMeter.IsPackage));

        var second = 68 + 6 + platform.Length;
        var v2 = new byte[second + 6 + package.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(v2.AsSpan(66), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(v2.AsSpan(72), (ushort)platform.Length);
        platform.CopyTo(v2, 74);
        BinaryPrimitives.WriteUInt16LittleEndian(v2.AsSpan(second + 4), (ushort)package.Length);
        package.CopyTo(v2, second + 6);
        Assert.Equal((1, 2), WindowsEnergyMeter.FindChannel(2, v2, WindowsEnergyMeter.IsPackage));
        Assert.Null(WindowsEnergyMeter.FindChannel(2, v2.AsSpan(0, v2.Length - 1), WindowsEnergyMeter.IsPackage));
        Assert.Null(WindowsEnergyMeter.FindChannel(2, v2, WindowsInputPower.IsInputChannel));
    }

    [Fact]
    public void ReadsInputPowerOnlyInKnownUnitsAndWithMeasurementSupport()
    {
        Assert.Equal(45.25, WindowsInputPower.InputWatts(0, 1, 7, -3, 45250));
        Assert.Equal(45, WindowsInputPower.InputWatts(0, 3, 7, 0, 45));
        Assert.Null(WindowsInputPower.InputWatts(null, null, null, null, 0));
        Assert.Null(WindowsInputPower.InputWatts(0, 1, 7, 0, 0));
        Assert.Null(WindowsInputPower.InputWatts(1, 1, 7, 0, 45));
        Assert.Null(WindowsInputPower.InputWatts(0, 257, 7, 0, 45));
        Assert.Null(WindowsInputPower.InputWatts(0, 0, 7, 0, 45));
        Assert.Null(WindowsInputPower.InputWatts(0, 1, 5, 0, 45));
        Assert.Null(WindowsInputPower.InputWatts(0, 1, 7, null, 45));
        Assert.Null(WindowsInputPower.InputWatts(0, 1, 7, -3, int.MaxValue));
    }

    [Theory]
    [InlineData("USB-C Input Power", true)]
    [InlineData("AC Adapter Input Power", true)]
    [InlineData("System Input Power", true)]
    [InlineData("System Power", false)]
    [InlineData("USB-C Power Limit", false)]
    [InlineData("Socket Power", false)]
    [InlineData("Apu Power", false)]
    public void DistinguishesInputChannelsFromSubsystemsAndLimits(string name, bool input)
    {
        var channel = Encoding.Unicode.GetBytes(name + "\0");
        var metadata = new byte[72 + channel.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(metadata.AsSpan(70), (ushort)channel.Length);
        channel.CopyTo(metadata, 72);
        Assert.Equal(input, WindowsEnergyMeter.FindChannel(1, metadata, WindowsInputPower.IsInputChannel).HasValue);
    }

    [Fact]
    public void ConvertsEnergyMeterDeltasWithoutUsingResetOrStaleCounters()
    {
        static byte[] Reading(ulong energy, ulong time)
        {
            var bytes = new byte[16];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, energy);
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), time);
            return bytes;
        }

        var before = Reading(1_000_000_000, 30_000_000);
        Assert.Equal(7.2, WindowsEnergyMeter.AverageWatts(before, Reading(3_000_000_000, 40_000_000))!.Value, 6);
        Assert.Null(WindowsEnergyMeter.AverageWatts(before, Reading(0, 40_000_000)));
        Assert.Null(WindowsEnergyMeter.AverageWatts(before, Reading(3_000_000_000, 30_000_000)));
        Assert.Null(WindowsEnergyMeter.AverageWatts(before, Reading(3_000_000_000, 200_000_000)));
        Assert.Equal(28d, WindowsCpuTraySensors.KnownTdp("AMD Ryzen AI 9 HX 470 w/ Radeon 890M"));
        Assert.Null(WindowsCpuTraySensors.KnownTdp("AMD Ryzen AI 9 HX 475"));
    }

    [Theory]
    [InlineData("pid_432_luid_0x00000000_0x01234abc_phys_1_eng_7_engtype_3D", 432, 7, "3D")]
    [InlineData("pid_432_luid_0x00000000_0x01234abc_phys_1_eng_8_engtype_VideoDecode", 432, 8, "VideoDecode")]
    public void SeparatesGpuAdapterEngineAndProcess(string instance, int pid, int index, string engineType)
    {
        Assert.True(WindowsHardwareCounters.TryParseEngine(instance, out var engine));
        Assert.NotNull(engine);
        Assert.Equal(pid, engine.Pid);
        Assert.Equal(index, engine.Index);
        Assert.Equal(engineType, engine.Type);
        Assert.Equal(WindowsHardwareCounters.AdapterId("luid_0x00000000_0x01234abc_phys_1"), engine.Adapter);
        Assert.NotEqual(WindowsHardwareCounters.AdapterId("luid_0x00000000_0x01234abc_phys_0"), engine.Adapter);
        Assert.False(WindowsHardwareCounters.TryParseEngine("pid_4_badformat", out _));
    }

    [Fact]
    public void NormalizesWmiAndDisplayConfigIdentitiesWithoutLeakingTheSourceValue()
    {
        var native = WindowsDisplayProvider.NormalizeMonitor(@"\\?\DISPLAY#ID01#PORT123#{7a9g}");
        var wmi = WindowsDisplayProvider.NormalizeMonitor(@"DISPLAY\ID01\PORT123_0");
        Assert.Equal(native, wmi);
        Assert.False((TelemetryPreferences.Default() with { Providers = [] }).IsValid());
    }
}
