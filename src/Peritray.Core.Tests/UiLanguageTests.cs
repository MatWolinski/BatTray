namespace Peritray.Core.Tests;

public class UiLanguageTests
{
    [Theory]
    [InlineData(null, "pl", "pl")]     // follows the system
    [InlineData(null, "en", "en")]
    [InlineData(null, "de", "en")]     // unsupported system language -> English
    [InlineData(null, "", "en")]
    [InlineData("pl", "en", "pl")]     // an explicit choice wins
    [InlineData("en", "pl", "en")]
    [InlineData("PL", "en", "pl")]     // hand-edited file
    [InlineData("fr", "pl", "pl")]     // unknown value is ignored, system is used
    public void Resolve(string? setting, string system, string expected) =>
        Assert.Equal(expected, UiLanguage.Resolve(setting, system));

    [Fact]
    public void Settings_Language_RoundTripsAndIsNormalized()
    {
        string dir = Path.Combine(Path.GetTempPath(), "peritray-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(Path.Combine(dir, "settings.json"));

            store.Save(new PeritraySettings { Language = "en" });
            Assert.Equal("en", store.Load().Language);

            store.Save(new PeritraySettings { Language = "klingon" });
            Assert.Null(store.Load().Language);

            store.Save(new PeritraySettings());
            Assert.Null(store.Load().Language);   // default: follow the system
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
