namespace BatTray.Core;

/// <summary>User settings. Plain data; see <see cref="SettingsStore"/> for persistence.</summary>
public sealed class BatTraySettings
{
    public const int DefaultLowBatteryPercent = 20;
    public const int DefaultPollSeconds = 60;

    /// <summary>At or below this charge the widget turns red.</summary>
    public int LowBatteryPercent { get; set; } = DefaultLowBatteryPercent;

    /// <summary>How often devices are read.</summary>
    public int PollSeconds { get; set; } = DefaultPollSeconds;

    /// <summary>Also show an icon in the notification area.</summary>
    public bool ShowTrayIcon { get; set; }

    /// <summary>"pl" or "en"; null means follow the system language. See <see cref="UiLanguage"/>.</summary>
    public string? Language { get; set; }

    /// <summary>Devices seen so far, by the name they report, and whether to show them. New ones default to on.</summary>
    public Dictionary<string, bool> Devices { get; set; } = new();

    /// <summary>Names the user gave devices, by the name they report.</summary>
    public Dictionary<string, string> Names { get; set; } = new();

    public string DisplayName(string device) => Names.GetValueOrDefault(device, device);

    /// <summary>An empty name, or the reported one, goes back to the reported name.</summary>
    public void Rename(string device, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name == device) Names.Remove(device);
        else Names[device] = name;
    }

    /// <summary>Repairs values a hand-edited file may contain.</summary>
    public BatTraySettings Normalize()
    {
        LowBatteryPercent = Math.Clamp(LowBatteryPercent, 5, 50);
        PollSeconds = Math.Clamp(PollSeconds, 10, 3600);
        Language = UiLanguage.Normalize(Language);
        Devices ??= new();
        Names ??= new();
        foreach (var device in Names.Keys.Where(k => string.IsNullOrWhiteSpace(Names[k])).ToList()) Names.Remove(device);
        return this;
    }
}
