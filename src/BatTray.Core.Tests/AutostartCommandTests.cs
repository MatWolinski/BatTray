using BatTray.Core;
using Xunit;

namespace BatTray.Core.Tests;

public class AutostartCommandTests
{
    [Theory]
    [InlineData("\"C:\\here\\a.exe\"", false)]
    [InlineData("\"C:\\gone\\a.exe\"", true)]
    [InlineData("\"C:\\here\\dotnet.exe\" \"C:\\gone\\a.dll\"", true)]   // the "dotnet run" form
    [InlineData("C:\\gone\\a.exe", false)]                              // not written by us: leave it alone
    public void IsStale_WhenAQuotedFileIsMissing(string command, bool stale) =>
        Assert.Equal(stale, AutostartCommand.IsStale(command, path => path.StartsWith("C:\\here\\")));

    [Theory]
    [InlineData("0.1.1", "0.1.15", true)]
    [InlineData("0.1.15", "0.1.1", false)]
    [InlineData("0.1.15", "0.1.15", false)]
    [InlineData("0.1.1+abc", "0.1.15+def", true)]
    [InlineData("0.0.0-dev", "0.1.15", true)]
    [InlineData(null, "0.1.15", true)]
    [InlineData("0.1.1", "0.0.0-dev", false)]
    public void IsOlder_ComparesReleaseVersions(string? target, string running, bool older) =>
        Assert.Equal(older, AutostartCommand.IsOlder(target, running));
}
