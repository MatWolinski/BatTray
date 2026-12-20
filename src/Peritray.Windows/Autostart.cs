using System.Reflection;
using Microsoft.Win32;

namespace Peritray.Windows;

/// <summary>Start with Windows, through the per-user Run key. Only changed by an explicit user action.</summary>
internal static class Autostart
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Peritray";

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

    private static string Command()
    {
        string exe = Environment.ProcessPath!;
        // Under "dotnet run" the process is dotnet.exe itself, so it needs the app's dll as an argument.
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return $"\"{exe}\" \"{Assembly.GetEntryAssembly()!.Location}\"";
        return $"\"{exe}\"";
    }
}
