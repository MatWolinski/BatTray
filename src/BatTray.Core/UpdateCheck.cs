using System.Text.Json;

namespace BatTray.Core;

public static class UpdateCheck
{
    /// <summary>The version in GitHub's "latest release" JSON if it is newer than <paramref name="current"/>,
    /// otherwise null. Anything unreadable also gives null.</summary>
    public static string? NewerVersion(string releaseJson, string current)
    {
        try
        {
            using var document = JsonDocument.Parse(releaseJson);
            if (!document.RootElement.TryGetProperty("tag_name", out var tag)) return null;
            return Version.TryParse(tag.GetString()?.TrimStart('v'), out var latest)
                && Version.TryParse(current, out var installed) && latest > installed
                ? latest.ToString()
                : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
