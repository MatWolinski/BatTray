namespace BatTray.Core.Tests;

public sealed class DeviceIconTests
{
    [Theory]
    [InlineData(DeviceIcon.Auto, DeviceKind.Mouse, DeviceGlyph.Mouse)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Keyboard, DeviceGlyph.Keyboard)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Headset, DeviceGlyph.Headset)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Unknown, DeviceGlyph.Question)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Other, DeviceGlyph.Question)]
    [InlineData(DeviceIcon.Gamepad, DeviceKind.Mouse, DeviceGlyph.Gamepad)]
    [InlineData(DeviceIcon.Speaker, DeviceKind.Unknown, DeviceGlyph.Speaker)]
    [InlineData(DeviceIcon.None, DeviceKind.Mouse, null)]
    public void Resolve(DeviceIcon icon, DeviceKind kind, DeviceGlyph? expected) =>
        Assert.Equal(expected, DeviceIcons.Resolve(icon, kind));

    [Fact]
    public void SetIcon_Stores_AndAutoRemoves()
    {
        var s = new BatTraySettings();
        s.SetIcon("Pad", DeviceIcon.Gamepad);
        Assert.Equal(DeviceIcon.Gamepad, s.IconFor("Pad"));
        s.SetIcon("Pad", DeviceIcon.Auto);
        Assert.Empty(s.Icons);
    }

    [Theory]
    [InlineData("Toaster")]
    [InlineData("99")]
    [InlineData("")]
    [InlineData(null)]
    public void IconFor_UnknownValue_IsAuto(string? stored)
    {
        var s = new BatTraySettings { Icons = { ["X"] = stored! } };
        Assert.Equal(DeviceIcon.Auto, s.IconFor("X"));
    }

    [Fact]
    public void Normalize_NullIcons_BecomesEmpty() =>
        Assert.Empty(new BatTraySettings { Icons = null! }.Normalize().Icons);
}
