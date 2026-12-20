namespace Peritray.Core;

public enum DeviceKind { Unknown, Keyboard, Mouse, Headset, Other }

/// <summary>Best-effort guess of a device's kind from the name it reports, for sources that do not say.</summary>
public static class DeviceKindGuesser
{
    private static readonly (string[] Words, DeviceKind Kind)[] Rules =
    {
        (new[] { "keyboard", "klawiatur" }, DeviceKind.Keyboard),
        (new[] { "mouse", "mysz", "mysi", "trackball" }, DeviceKind.Mouse),
        (new[] { "headphone", "headset", "earbud", "earphone", "buds", "słuchawk", "momentum" }, DeviceKind.Headset),
    };

    public static DeviceKind FromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return DeviceKind.Unknown;
        foreach (var (words, kind) in Rules)
            if (words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)))
                return kind;
        return DeviceKind.Unknown;
    }
}
