using System.Diagnostics;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>Asks GitHub whether a newer release exists. It installs only when the user asks.</summary>
internal static class LatestRelease
{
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
            // Not the REST API: it allows 60 anonymous requests an hour per IP address, shared with everyone behind it.
            // The web page redirects to the latest tag and has no such limit.
            using var request = new HttpRequestMessage(HttpMethod.Head, PageUrl);
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return UpdateCheck.NewerVersion(response.RequestMessage!.RequestUri!, Application.ProductVersion);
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
