using System.Text.Json;

namespace Peritray.Core;

/// <summary>Reads and writes settings as JSON. Never throws on a missing or damaged file.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _path;

    public SettingsStore(string path) => _path = path;

    public PeritraySettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new PeritraySettings();
            var settings = JsonSerializer.Deserialize<PeritraySettings>(File.ReadAllText(_path), Options);
            return (settings ?? new PeritraySettings()).Normalize();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new PeritraySettings();
        }
    }

    public void Save(PeritraySettings settings)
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
