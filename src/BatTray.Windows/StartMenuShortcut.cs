namespace BatTray.Windows;

/// <summary>A Start menu entry, so that searching Windows for "BatTray" finds the program wherever it was
/// unzipped.</summary>
internal static class StartMenuShortcut
{
    /// <summary>Creates the shortcut, or repoints it after the program was moved. Never throws.</summary>
    public static void Ensure()
    {
        string exe = Environment.ProcessPath!;
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BatTray.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var link = shell.CreateShortcut(path);   // reads the existing one, if any
            if (string.Equals((string)link.TargetPath, exe, StringComparison.OrdinalIgnoreCase)) return;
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
