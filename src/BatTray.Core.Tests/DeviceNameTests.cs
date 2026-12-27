using BatTray.Core;
using Xunit;

namespace BatTray.Core.Tests;

public class DeviceNameTests
{
    private readonly BatTraySettings _settings = new();

    [Fact]
    public void ShowsTheReportedNameUntilRenamed()
    {
        Assert.Equal("MOMENTUM 4", _settings.DisplayName("MOMENTUM 4"));
        _settings.Rename("MOMENTUM 4", "  Słuchawki ");
        Assert.Equal("Słuchawki", _settings.DisplayName("MOMENTUM 4"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("MOMENTUM 4")]
    public void AnEmptyOrOriginalName_RemovesTheCustomOne(string name)
    {
        _settings.Rename("MOMENTUM 4", "Słuchawki");
        _settings.Rename("MOMENTUM 4", name);
        Assert.Empty(_settings.Names);
    }

    [Fact]
    public void Normalize_RepairsAHandEditedFile()
    {
        _settings.Names = null!;
        Assert.Empty(_settings.Normalize().Names);

        _settings.Names = new() { ["a"] = "  ", ["b"] = null!, ["c"] = "Mysz" };
        Assert.Equal(["c"], _settings.Normalize().Names.Keys);
    }
}
