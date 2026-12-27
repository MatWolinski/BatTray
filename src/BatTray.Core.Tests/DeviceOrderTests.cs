using BatTray.Core;
using Xunit;

namespace BatTray.Core.Tests;

public class DeviceOrderTests
{
    private readonly BatTraySettings _settings = new();

    [Fact]
    public void UnorderedDevicesAreSortedByTheNameShown()
    {
        _settings.Rename("c", "A");
        Assert.Equal(["c", "a", "b"], _settings.Sorted(["b", "c", "a"]));
    }

    [Fact]
    public void MoveChangesTheOrder_AndStopsAtTheEnds()
    {
        _settings.Move(["a", "b", "c"], "c", -1);
        Assert.Equal(["a", "c", "b"], _settings.Sorted(["a", "b", "c"]));

        _settings.Move(["a", "c", "b"], "a", -1);
        _settings.Move(["a", "c", "b"], "b", +1);
        Assert.Equal(["a", "c", "b"], _settings.Sorted(["a", "b", "c"]));
    }

    [Fact]
    public void AnAbsentDevice_KeepsItsPlace()
    {
        _settings.Order = ["a", "away", "b"];
        _settings.Move(["a", "b"], "b", -1);
        Assert.Equal(["b", "away", "a"], _settings.Order);
    }

    [Fact]
    public void ANewDeviceGoesLast()
    {
        _settings.Order = ["b"];
        Assert.Equal(["b", "a"], _settings.Sorted(["a", "b"]));
    }

    [Fact]
    public void Normalize_RepairsAMissingList()
    {
        _settings.Order = null!;
        Assert.Empty(_settings.Normalize().Order);
    }
}
