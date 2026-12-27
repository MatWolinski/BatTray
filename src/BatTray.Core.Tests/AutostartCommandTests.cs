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
}
