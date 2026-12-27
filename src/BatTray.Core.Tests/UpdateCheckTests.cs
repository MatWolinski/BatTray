namespace BatTray.Core.Tests;

public class UpdateCheckTests
{
    [Theory]
    [InlineData("""{"tag_name":"v0.1.2"}""", "0.1.1", "0.1.2")]
    [InlineData("""{"tag_name":"v0.10.0"}""", "0.9.0", "0.10.0")]   // compared as numbers, not text
    [InlineData("""{"tag_name":"v0.1.1"}""", "0.1.1", null)]
    [InlineData("""{"tag_name":"v0.1.0"}""", "0.1.1", null)]
    [InlineData("""{"tag_name":"v0.1.2"}""", "0.0.0-dev", null)]     // local builds never nag
    [InlineData("""{"tag_name":"nightly"}""", "0.1.1", null)]
    [InlineData("""{"message":"Not Found"}""", "0.1.1", null)]
    [InlineData("not json", "0.1.1", null)]
    public void NewerVersion(string json, string current, string? expected) =>
        Assert.Equal(expected, UpdateCheck.NewerVersion(json, current));
}
