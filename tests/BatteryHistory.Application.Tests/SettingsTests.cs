using System.Text.Json;

namespace BatteryHistory.Application.Tests;

public sealed class SettingsTests
{
    [Fact]
    public void MissingSettingsUseTheSystemTheme()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");

        Assert.Equal(AppTheme.System, ApplicationSettings.Load(path).Theme);
    }

    [Theory]
    [InlineData("""{"theme":"dark"}""", AppTheme.Dark)]
    [InlineData("""{"theme":"light"}""", AppTheme.Light)]
    [InlineData("{}", AppTheme.System)]
    public void ReadsLocalizedIndependentThemeSetting(string json, AppTheme expected)
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-settings-");
        try
        {
            var path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(path, json);

            Assert.Equal(expected, ApplicationSettings.Load(path).Theme);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("""{"theme":99}""")]
    [InlineData("""{"theme":"invalid"}""")]
    [InlineData("null")]
    public void RejectsInvalidSettings(string json)
    {
        var directory = Directory.CreateTempSubdirectory("BatteryHistory-settings-");
        try
        {
            var path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(path, json);

            Assert.Throws<JsonException>(() => ApplicationSettings.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}

public sealed class StoragePathsTests
{
    [Fact]
    public void StorageModesUseDistinctDatabaseFiles()
    {
        var root = Path.GetTempPath();
        var development = StoragePaths.Resolve([], localApplicationData: Path.Combine(root, "local"));
        var installed = StoragePaths.Resolve(["--installed"], localApplicationData: Path.Combine(root, "local"),
            commonApplicationData: Path.Combine(root, "common"));
        var portable = StoragePaths.Resolve(["--portable"], applicationDirectory: Path.Combine(root, "portable"));

        Assert.Contains(Path.Combine("Development", "data"), development.DatabaseFile, StringComparison.Ordinal);
        Assert.Equal(Path.Combine(root, "common", "BatteryHistory", "data", "battery-history.sqlite"), installed.DatabaseFile);
        Assert.Equal(Path.Combine(root, "portable", "data", "battery-history.sqlite"), portable.DatabaseFile);
    }

    [Fact]
    public void PortableModeRejectsServiceHosting()
    {
        Assert.Throws<ArgumentException>(() => StoragePaths.Resolve(["--portable"], isService: true));
    }

    [Fact]
    public void PortableModeRejectsTheInstalledDataDirectory()
    {
        var commonRoot = Path.GetTempPath();
        var installedRoot = Path.Combine(commonRoot, "BatteryHistory");

        Assert.Throws<ArgumentException>("applicationDirectory", () =>
            StoragePaths.Resolve(["--portable"], applicationDirectory: installedRoot, commonApplicationData: commonRoot));
    }
}
