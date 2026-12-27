using System.Diagnostics;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>Asks GitHub whether a newer release exists. Nothing is downloaded or installed.</summary>
internal static class LatestRelease
{
    private const string ApiUrl = "https://api.github.com/repos/MatWolinski/BatTray/releases/latest";
    private const string PageUrl = "https://github.com/MatWolinski/BatTray/releases/latest";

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

    public static void OpenPage() => Process.Start(new ProcessStartInfo(PageUrl) { UseShellExecute = true });
}
