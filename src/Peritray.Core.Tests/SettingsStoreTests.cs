namespace Peritray.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "peritray-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "nested", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_MissingFile_GivesDefaults()
    {
        var s = new SettingsStore(FilePath).Load();

        Assert.Equal(20, s.LowBatteryPercent);
        Assert.Equal(60, s.PollSeconds);
        Assert.Empty(s.Devices);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips_AndCreatesDirectory()
    {
        var store = new SettingsStore(FilePath);

        store.Save(new PeritraySettings
        {
            LowBatteryPercent = 30,
            PollSeconds = 300,
            Devices = { ["G502 X PLUS"] = false, ["Other"] = true },
        });
        var loaded = store.Load();

        Assert.Equal(30, loaded.LowBatteryPercent);
        Assert.Equal(300, loaded.PollSeconds);
        Assert.False(loaded.Devices["G502 X PLUS"]);
        Assert.True(loaded.Devices["Other"]);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("null")]
    public void Load_DamagedFile_GivesDefaults(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        var s = new SettingsStore(FilePath).Load();

        Assert.Equal(20, s.LowBatteryPercent);
        Assert.Empty(s.Devices);
    }

    [Fact]
    public void Load_OutOfRangeValues_AreClamped()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "LowBatteryPercent": 99, "PollSeconds": 1 }""");

        var s = new SettingsStore(FilePath).Load();

        Assert.Equal(50, s.LowBatteryPercent);
        Assert.Equal(10, s.PollSeconds);
    }

    [Fact]
    public void Load_NullDevices_BecomesEmpty()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "Devices": null }""");

        Assert.Empty(new SettingsStore(FilePath).Load().Devices);
    }
}
