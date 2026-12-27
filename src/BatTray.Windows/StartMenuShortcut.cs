using System.Diagnostics;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>A Start menu entry, so that searching Windows for "BatTray" finds the program wherever it was
/// unzipped. It stays on the newest version that was run.</summary>
internal static class StartMenuShortcut
{
    /// <summary>Creates the shortcut, or repoints it if its target is gone or is an older version. Never throws.
    /// </summary>
    public static void Ensure()
    {
        string exe = Environment.ProcessPath!;
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BatTray.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var link = shell.CreateShortcut(path);   // reads the existing one, if any
            string target = link.TargetPath;
            if (string.Equals(target, exe, StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(target) && !AutostartCommand.IsOlder(
                    FileVersionInfo.GetVersionInfo(target).ProductVersion, Application.ProductVersion)) return;
            link.TargetPath = exe;
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            link.Save();
        }
        catch (Exception)
        {
            // Only a convenience: the program works without it.
        }
    }
}
