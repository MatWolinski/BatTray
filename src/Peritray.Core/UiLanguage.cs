namespace Peritray.Core;

/// <summary>Which UI language to use: the user's choice if there is one, otherwise the system's.</summary>
public static class UiLanguage
{
    public const string Polish = "pl";
    public const string English = "en";

    /// <summary>The setting if it names a supported language, otherwise null ("follow the system").</summary>
    public static string? Normalize(string? setting)
    {
        string? value = setting?.Trim().ToLowerInvariant();
        return value is Polish or English ? value : null;
    }

    /// <summary>
    /// The language to show. With no explicit choice the system language is used if supported; any other
    /// system language falls back to English.
    /// </summary>
    public static string Resolve(string? setting, string systemLanguage) =>
        Normalize(setting)
        ?? (string.Equals(systemLanguage, Polish, StringComparison.OrdinalIgnoreCase) ? Polish : English);
}
