namespace BatTray.Core;

/// <summary>The command line stored for "start with Windows": one or more quoted paths.</summary>
public static class AutostartCommand
{
    /// <summary>True if a file the command names is gone, typically because the program's folder was moved.</summary>
    public static bool IsStale(string command, Func<string, bool> fileExists) =>
        command.Split('"').Where((_, i) => i % 2 == 1).Any(path => !fileExists(path));
}
