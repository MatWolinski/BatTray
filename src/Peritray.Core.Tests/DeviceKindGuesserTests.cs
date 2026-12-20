namespace Peritray.Core.Tests;

public class DeviceKindGuesserTests
{
    [Theory]
    [InlineData("Logitech Wireless Keyboard", DeviceKind.Keyboard)]
    [InlineData("Klawiatura Bluetooth", DeviceKind.Keyboard)]
    [InlineData("BT Mouse M557", DeviceKind.Mouse)]
    [InlineData("Mysz bezprzewodowa", DeviceKind.Mouse)]
    [InlineData("Sony WH Headphones", DeviceKind.Headset)]
    [InlineData("Słuchawki Bluetooth", DeviceKind.Headset)]
    [InlineData("MOMENTUM 4", DeviceKind.Headset)]
    [InlineData("AULA F75Max-3", DeviceKind.Unknown)]
    [InlineData("", DeviceKind.Unknown)]
    [InlineData(null, DeviceKind.Unknown)]
    public void FromName(string? name, DeviceKind expected) =>
        Assert.Equal(expected, DeviceKindGuesser.FromName(name));
}
