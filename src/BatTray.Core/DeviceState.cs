namespace BatTray.Core;

/// <summary>What is known about one device. A brief dropout changes nothing; a longer silence makes it
/// asleep, keeping its last reading, and after <see cref="Forget"/> it is dropped.</summary>
public sealed class DeviceState(string name, DeviceKind kind)
{
    private const int MissesBeforeAsleep = 3;
    private static readonly TimeSpan Forget = TimeSpan.FromHours(12);

    private int _misses;

    public string Name { get; } = name;
    public DeviceKind Kind { get; set; } = kind;

    /// <summary>The latest reading; null if the device is not to be shown.</summary>
    public DeviceStatus? Last { get; private set; }

    /// <summary>When <see cref="Last"/> was read.</summary>
    public DateTime SeenAt { get; private set; }

    public bool IsAsleep => Last is not null && _misses >= MissesBeforeAsleep;

    public void Record(DeviceStatus? status, DateTime now)
    {
        if (status is not null)
        {
            (Last, SeenAt, _misses) = (status, now, 0);
        }
        else if (++_misses >= MissesBeforeAsleep && (Last?.Percent is null || now - SeenAt > Forget))
        {
            Last = null;
        }
    }
}
