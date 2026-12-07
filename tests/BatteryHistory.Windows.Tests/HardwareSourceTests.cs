using BatteryHistory.Contracts;
using BatteryHistory.Windows;

namespace BatteryHistory.Windows.Tests;

public sealed class HardwareSourceTests
{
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
