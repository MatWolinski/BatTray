namespace BatTray.Core;

/// <summary>Decides when to warn about a low battery: once per discharge, not on every read.</summary>
public sealed class LowBatteryAlert
{
    // Readings can wobble around the threshold; only a clear rise counts as having been recharged.
    private const int RearmMargin = 5;

    private readonly HashSet<string> _warned = new();

    public bool ShouldNotify(string device, DeviceStatus status, int threshold)
    {
        if (status.Percent is not int percent) return false;
        if (status.IsCharging || percent > threshold + RearmMargin)
        {
            _warned.Remove(device);
            return false;
        }
        return percent <= threshold && _warned.Add(device);
    }
}
