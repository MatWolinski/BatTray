namespace BatTray.Core;

/// <summary>The icon the user chose for a device.</summary>
public enum DeviceIcon { Auto, Mouse, Keyboard, Headset, Gamepad, Speaker, None }

/// <summary>What is actually drawn next to a device's charge.</summary>
public enum DeviceGlyph { Mouse, Keyboard, Headset, Gamepad, Speaker, Question }

public static class DeviceIcons
{
    /// <summary>Null means draw no icon.</summary>
    public static DeviceGlyph? Resolve(DeviceIcon icon, DeviceKind detected) => icon switch
    {
        DeviceIcon.Mouse => DeviceGlyph.Mouse,
        DeviceIcon.Keyboard => DeviceGlyph.Keyboard,
        DeviceIcon.Headset => DeviceGlyph.Headset,
        DeviceIcon.Gamepad => DeviceGlyph.Gamepad,
        DeviceIcon.Speaker => DeviceGlyph.Speaker,
        DeviceIcon.None => null,
        _ => detected switch
        {
            DeviceKind.Mouse => DeviceGlyph.Mouse,
            DeviceKind.Keyboard => DeviceGlyph.Keyboard,
            DeviceKind.Headset => DeviceGlyph.Headset,
            _ => DeviceGlyph.Question,
        },
    };
}
