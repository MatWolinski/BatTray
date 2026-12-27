using BatTray.Core;
using Xunit;

namespace BatTray.Core.Tests;

public class LowBatteryAlertTests
{
    private readonly LowBatteryAlert _alert = new();

    private bool Read(int? percent, bool charging = false, string name = "Mouse") =>
        _alert.ShouldNotify(name, new DeviceStatus(percent, charging), threshold: 20);

    [Fact]
    public void NotifiesOnceAtOrBelowTheThreshold()
    {
        Assert.False(Read(21));
        Assert.True(Read(20));
        Assert.False(Read(19));
    }

    [Fact]
    public void SmallRiseAboveTheThreshold_DoesNotRepeat()
    {
        Assert.True(Read(20));
        Assert.False(Read(23));
        Assert.False(Read(20));
    }

    [Fact]
    public void RearmsAfterARealRiseOrCharging()
    {
        Assert.True(Read(20));
        Assert.False(Read(26));
        Assert.True(Read(20));
        Assert.False(Read(20, charging: true));
        Assert.True(Read(20));
    }

    [Fact]
    public void DevicesAreIndependent_AndAnUnknownLevelIsIgnored()
    {
        Assert.False(Read(null));
        Assert.True(Read(10));
        Assert.True(Read(10, name: "Keyboard"));
    }
}
