using System.Reflection;
using System.Resources;

namespace Peritray.Windows;

/// <summary>Lookup for the Polish UI strings in Strings.resx.</summary>
internal static class Strings
{
    private static readonly ResourceManager Manager = new("Peritray.Windows.Strings", Assembly.GetExecutingAssembly());

    public static string Get(string key) => Manager.GetString(key) ?? key;
}
