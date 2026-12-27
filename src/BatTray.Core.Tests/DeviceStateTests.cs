using BatTray.Core;
using Xunit;

namespace BatTray.Core.Tests;

public class DeviceStateTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly DeviceState _state = new("Mouse", DeviceKind.Mouse);

    private void Miss(int times, DateTime at)
    {
        for (int i = 0; i < times; i++) _state.Record(null, at);
    }

    [Fact]
    public void ABriefDropout_IsNotSleep()
    {
        _state.Record(new DeviceStatus(53, false), Start);
        Miss(2, Start);
        Assert.False(_state.IsAsleep);
    }

    [Fact]
    public void AfterThreeMisses_KeepsTheLastReadingAsAsleep_UntilItAnswersAgain()
    {
        _state.Record(new DeviceStatus(53, false), Start);
        Miss(3, Start.AddMinutes(3));
        Assert.True(_state.IsAsleep);
        Assert.Equal(53, _state.Last?.Percent);
        Assert.Equal(Start, _state.SeenAt);

        _state.Record(new DeviceStatus(52, false), Start.AddHours(1));
        Assert.False(_state.IsAsleep);
    }

    [Fact]
    public void IsForgottenAfterTwelveHours()
    {
        _state.Record(new DeviceStatus(53, false), Start);
        Miss(3, Start.AddHours(13));
        Assert.Null(_state.Last);
        Assert.False(_state.IsAsleep);
    }

    [Fact]
    public void WithoutALevel_ThereIsNothingToShowWhileAsleep()
    {
        _state.Record(new DeviceStatus(null, false), Start);
        Miss(3, Start);
        Assert.Null(_state.Last);
    }
}
