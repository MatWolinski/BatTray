using System.Text.Json;

namespace BatTray.Core;

/// <summary>Reads and writes settings as JSON. Never throws on a missing or damaged file.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BatTray", "settings.json");

    private readonly string _path;

    public SettingsStore(string path) => _path = path;

    public BatTraySettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new BatTraySettings();
            var settings = JsonSerializer.Deserialize<BatTraySettings>(File.ReadAllText(_path), Options);
            return (settings ?? new BatTraySettings()).Normalize();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new BatTraySettings();
        }
    }

    public void Save(BatTraySettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Write beside the target and swap, so a crash cannot leave a half-written settings file.
            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience; failing to save must not take the app down.
        }
    }
}
