using System.Diagnostics;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>Asks GitHub whether a newer release exists. It installs only when the user asks.</summary>
internal static class LatestRelease
{
    private const string ApiUrl = "https://api.github.com/repos/MatWolinski/BatTray/releases/latest";
    private const string PageUrl = "https://github.com/MatWolinski/BatTray/releases/latest";

    private const string DownloadUrl = "https://github.com/MatWolinski/BatTray/releases/download";

    /// <summary>Tells the started program that the one it replaces is still closing.</summary>
    public const string UpdatedArgument = "--updated";

    /// <summary>The newer version, or null when there is none or GitHub cannot be reached.</summary>
    public static async Task<string?> FindNewerAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BatTray");   // GitHub rejects requests without one
            return UpdateCheck.NewerVersion(await client.GetStringAsync(ApiUrl), Application.ProductVersion);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Downloads that release, swaps it in place of this program and starts it. On false nothing has
    /// changed; on true the caller must exit.</summary>
    public static async Task<bool> InstallAsync(string version)
    {
        try
        {
            string zipUrl = $"{DownloadUrl}/v{version}/BatTray-v{version}-win-x64.zip";
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            byte[] zip = await client.GetByteArrayAsync(zipUrl);
            string checksum = await client.GetStringAsync(zipUrl + ".sha256");

            string exe = Environment.ProcessPath!;
            await Task.Run(() => SelfUpdate.Install(zip, checksum, exe));
            try
            {
                Process.Start(new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = false })!.Dispose();
            }
            catch (Exception)
            {
                SelfUpdate.Rollback(exe);   // e.g. Smart App Control refuses the new file
                throw;
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void OpenPage() => Open(PageUrl);

    public static void OpenProjectPage() => Open("https://github.com/MatWolinski/BatTray");

    private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
