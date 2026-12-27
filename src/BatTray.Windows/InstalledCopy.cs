using Microsoft.Win32;

namespace BatTray.Windows;

/// <summary>The copy put in place by the installer (installer/BatTray.iss).</summary>
internal static class InstalledCopy
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BatTray_is1";

    /// <summary>The in-app update replaces only the exe, so "Installed apps" would keep showing the old version.
    /// Does nothing unless this is the installed copy. Never throws.</summary>
    public static void UpdateVersion()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true);
            if (key?.GetValue("InstallLocation") is string folder
                && string.Equals(folder.TrimEnd('\\'), Path.GetDirectoryName(Environment.ProcessPath),
                    StringComparison.OrdinalIgnoreCase))
                key.SetValue("DisplayVersion", Application.ProductVersion.Split('+')[0]);
        }
        catch (Exception)
        {
            // Only cosmetic.
        }
    }
}
