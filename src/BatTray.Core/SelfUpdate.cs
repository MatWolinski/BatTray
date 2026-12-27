using System.IO.Compression;
using System.Security.Cryptography;

namespace BatTray.Core;

/// <summary>
/// Replaces the running program's file with the one from a release zip. Windows allows renaming a running exe,
/// so the old one is moved aside and removed on a later start.
/// </summary>
public static class SelfUpdate
{
    private const string ExeName = "BatTray.Windows.exe";

    /// <summary>Throws <see cref="InvalidDataException"/> if the zip does not match the checksum or has no exe;
    /// the current file is then untouched.</summary>
    /// <param name="checksumFile">Output of sha256sum: the hash, then the file name.</param>
    public static void Install(byte[] zip, string checksumFile, string exePath)
    {
        string expected = checksumFile.Split(' ', 2)[0].Trim();
        if (!Convert.ToHexString(SHA256.HashData(zip)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Checksum mismatch.");

        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var entry = archive.GetEntry(ExeName) ?? throw new InvalidDataException($"No {ExeName} in the package.");

        // Unpack next to the target first, so a full disk cannot leave a half-written program.
        entry.ExtractToFile(exePath + ".new", overwrite: true);
        File.Move(exePath, exePath + ".old", overwrite: true);
        try
        {
            File.Move(exePath + ".new", exePath);
        }
        catch
        {
            File.Move(exePath + ".old", exePath);
            throw;
        }
    }

    /// <summary>Undoes <see cref="Install"/> when the new program cannot be started.</summary>
    public static void Rollback(string exePath) => File.Move(exePath + ".old", exePath, overwrite: true);

    /// <summary>Deletes the previous version. If it is still running, a later start gets it.</summary>
    public static void CleanUp(string exePath)
    {
        try { File.Delete(exePath + ".old"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
