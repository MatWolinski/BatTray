using System.IO.Compression;
using System.Security.Cryptography;

namespace BatTray.Core.Tests;

public sealed class SelfUpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("battray-test").FullName;
    private string Exe => Path.Combine(_dir, "BatTray.Windows.exe");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static byte[] Zip(string entry, string content)
    {
        var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        using (var writer = new StreamWriter(zip.CreateEntry(entry).Open()))
            writer.Write(content);
        return buffer.ToArray();
    }

    private static string Sum(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant() + " *x.zip\n";

    [Fact]
    public void Install_PutsTheNewExeInPlace_AndKeepsTheOldOne()
    {
        File.WriteAllText(Exe, "old");
        var zip = Zip("BatTray.Windows.exe", "new");

        SelfUpdate.Install(zip, Sum(zip), Exe);

        Assert.Equal("new", File.ReadAllText(Exe));
        Assert.Equal("old", File.ReadAllText(Exe + ".old"));
    }

    [Theory]
    [InlineData("BatTray.Windows.exe", false)]   // checksum of something else
    [InlineData("other.exe", true)]              // the expected file is not in the zip
    public void Install_LeavesTheExeAlone_WhenThePackageIsWrong(string entry, bool goodSum)
    {
        File.WriteAllText(Exe, "old");
        var zip = Zip(entry, "new");

        Assert.Throws<InvalidDataException>(() => SelfUpdate.Install(zip, goodSum ? Sum(zip) : Sum(new byte[1]), Exe));

        Assert.Equal("old", File.ReadAllText(Exe));
    }

    [Fact]
    public void Rollback_BringsTheOldExeBack()
    {
        File.WriteAllText(Exe, "old");
        var zip = Zip("BatTray.Windows.exe", "new");
        SelfUpdate.Install(zip, Sum(zip), Exe);

        SelfUpdate.Rollback(Exe);

        Assert.Equal("old", File.ReadAllText(Exe));
        Assert.False(File.Exists(Exe + ".old"));
    }

    [Fact]
    public void CleanUp_RemovesTheOldExe()
    {
        File.WriteAllText(Exe + ".old", "old");

        SelfUpdate.CleanUp(Exe);

        Assert.False(File.Exists(Exe + ".old"));
    }
}
