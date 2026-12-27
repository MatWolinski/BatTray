using System.Diagnostics;
using System.Reflection;
using BatTray.Core;
using Microsoft.Win32;

namespace BatTray.Windows;

/// <summary>Start with Windows, through the per-user Run key. Turned on or off only by the user.</summary>
internal static class Autostart
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "BatTray";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        if (enabled) key.SetValue(ValueName, Command());
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>If the user turned autostart on but the stored file is gone or is an older version, points it at
    /// this program. Returns the resource key of the message to show, or null if nothing changed.</summary>
    public static string? Repair()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        if (key?.GetValue(ValueName) is not string command) return null;

        string? message = null;
        if (AutostartCommand.IsStale(command, File.Exists))
            message = "AutostartRepaired";
        else if (command.Split('"') is ["", var target, ..]
                 && AutostartCommand.IsOlder(FileVersionInfo.GetVersionInfo(target).ProductVersion, Application.ProductVersion))
            message = "AutostartTakenOver";

        if (message is not null) Set(true);
        return message;
    }

    public static void ShowRepaired(string messageKey) =>
        MessageBox.Show(string.Format(Strings.Get(messageKey), Environment.ProcessPath), "BatTray",
            MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static string Command()
    {
        string exe = Environment.ProcessPath!;
        // Under "dotnet run" the process is dotnet.exe itself, so it needs the app's dll as an argument.
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return $"\"{exe}\" \"{Assembly.GetEntryAssembly()!.Location}\"";
        return $"\"{exe}\"";
    }
}
