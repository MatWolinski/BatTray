using System.Globalization;
using System.Reflection;
using System.Resources;
using Peritray.Core;

namespace Peritray.Windows;

/// <summary>
/// Lookup for the UI strings. Strings.resx is Polish and Strings.English.resx is English. Both are embedded in the
/// main assembly and read directly by name, so no satellite assemblies are involved. The file is deliberately not
/// called Strings.en.resx: the SDK treats ".en" as a culture and may move it into a satellite assembly (it does
/// on Windows), which this lookup would not find.
/// </summary>
internal static class Strings
{
    private static readonly Dictionary<string, ResourceManager> Managers = new()
    {
        [UiLanguage.Polish] = new("Peritray.Windows.Strings", Assembly.GetExecutingAssembly()),
        [UiLanguage.English] = new("Peritray.Windows.Strings.English", Assembly.GetExecutingAssembly()),
    };

    /// <summary>The language Windows is set to, if supported; otherwise English.</summary>
    public static string SystemLanguage =>
        UiLanguage.Resolve(null, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>The language in use: the user's choice, else the system's, else English.</summary>
    public static string Language { get; private set; } = UiLanguage.Polish;

    /// <summary>Picks the language from the setting (null = follow the system). Returns true if it changed.</summary>
    public static bool Use(string? setting)
    {
        string language = setting is null ? SystemLanguage : UiLanguage.Resolve(setting, SystemLanguage);
        if (language == Language) return false;
        Language = language;
        return true;
    }

    public static string Get(string key) =>
        Managers[Language].GetString(key, CultureInfo.InvariantCulture) ?? key;
}
