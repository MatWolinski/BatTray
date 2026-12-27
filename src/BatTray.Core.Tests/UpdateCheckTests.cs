namespace BatTray.Core.Tests;

public class UpdateCheckTests
{
    private const string Releases = "https://github.com/MatWolinski/BatTray/releases";

    [Theory]
    [InlineData("/tag/v0.1.2", "0.1.1", "0.1.2")]
    [InlineData("/tag/v0.10.0", "0.9.0", "0.10.0")]   // compared as numbers, not text
    [InlineData("/tag/v0.1.1", "0.1.1", null)]
    [InlineData("/tag/v0.1.0", "0.1.1", null)]
    [InlineData("/tag/v0.1.2", "0.0.0-dev", null)]     // local builds never nag
    [InlineData("/tag/nightly", "0.1.1", null)]
    [InlineData("", "0.1.1", null)]                    // no release: GitHub stays on the list page
    public void NewerVersion(string path, string current, string? expected) =>
        Assert.Equal(expected, UpdateCheck.NewerVersion(new Uri(Releases + path), current));
}
