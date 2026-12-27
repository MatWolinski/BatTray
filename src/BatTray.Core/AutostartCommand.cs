namespace BatTray.Core;

/// <summary>The command line stored for "start with Windows": one or more quoted paths.</summary>
public static class AutostartCommand
{
    /// <summary>True if a file the command names is gone, typically because the program's folder was moved.</summary>
    public static bool IsStale(string command, Func<string, bool> fileExists) =>
        command.Split('"').Where((_, i) => i % 2 == 1).Any(path => !fileExists(path));

    /// <summary>True if the running program is a release newer than the target, or the target's version cannot
    /// be read.</summary>
    public static bool IsOlder(string? targetVersion, string runningVersion) =>
        Parse(runningVersion) is { } running && (Parse(targetVersion) is not { } target || target < running);

    // A build may append "+commit" to the version.
    private static Version? Parse(string? version) =>
        Version.TryParse(version?.Split('+')[0], out var parsed) ? parsed : null;
}
