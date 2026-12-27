namespace BatTray.Core;

public static class UpdateCheck
{
    /// <summary>The version in the address GitHub's "latest release" page redirects to (".../releases/tag/v1.2.3")
    /// if it is newer than <paramref name="current"/>, otherwise null. Anything unreadable also gives null.</summary>
    public static string? NewerVersion(Uri releasePage, string current) =>
        Version.TryParse(releasePage.Segments[^1].TrimStart('v'), out var latest)
        && Version.TryParse(current, out var installed) && latest > installed
            ? latest.ToString()
            : null;
}
