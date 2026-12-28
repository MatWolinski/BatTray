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

    /// <summary>Icons the user chose, by the name the device reports. Kept as text, so a value this version does not
    /// know cannot make the whole file unreadable.</summary>
    public Dictionary<string, string> Icons { get; set; } = new();

    public DeviceIcon IconFor(string device) =>
        Enum.TryParse(Icons.GetValueOrDefault(device), out DeviceIcon icon) && Enum.IsDefined(icon) ? icon : DeviceIcon.Auto;

    public void SetIcon(string device, DeviceIcon icon)
    {
        if (icon == DeviceIcon.Auto) Icons.Remove(device);
        else Icons[device] = icon.ToString();
    }

    /// <summary>The order the user arranged devices in, by reported name.</summary>
    public List<string> Order { get; set; } = new();

    /// <summary>Arranged devices first, in that order; the rest by the name shown.</summary>
    public List<string> Sorted(IEnumerable<string> devices) => devices
        .OrderBy(d => Order.IndexOf(d) is var i && i >= 0 ? i : int.MaxValue)
        .ThenBy(DisplayName, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    /// <summary>Moves a device one place up (-1) or down (+1) among those currently listed.</summary>
    public void Move(IReadOnlyList<string> listed, string device, int step)
    {
        var moved = Sorted(listed);
        int from = moved.IndexOf(device), to = from + step;
        if (from < 0 || to < 0 || to >= moved.Count) return;
        (moved[from], moved[to]) = (moved[to], moved[from]);

        // Devices that are away keep their places; the listed ones are dealt into the remaining slots.
        var next = new Queue<string>(moved);
        Order = Order.Union(Sorted(listed)).ToList().Select(d => listed.Contains(d) ? next.Dequeue() : d).ToList();
    }

    /// <summary>Repairs values a hand-edited file may contain.</summary>
    public BatTraySettings Normalize()
    {
        LowBatteryPercent = Math.Clamp(LowBatteryPercent, 5, 50);
        PollSeconds = Math.Clamp(PollSeconds, 10, 3600);
        Language = UiLanguage.Normalize(Language);
        Devices ??= new();
        Names ??= new();
        Icons ??= new();
        Order ??= new();
        foreach (var device in Names.Keys.Where(k => string.IsNullOrWhiteSpace(Names[k])).ToList()) Names.Remove(device);
        return this;
    }
}
