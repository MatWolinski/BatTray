namespace Peritray.Core.Drivers.Hidpp;

/// <summary>
/// HID++ 2.0 feature 0x1004 (Unified Battery). Layout of GetStatus (function 1) was observed on a
/// G502 X PLUS: byte 0 = state of charge in %, byte 1 = level bucket, byte 2 = charging status,
/// byte 3 = external power. Verified on hardware: status 0 (discharging) and status 1 (charging,
/// cable plugged in, external power 1). Other status values are unverified; see docs/devices.md.
/// </summary>
public static class UnifiedBattery
{
    public const ushort FeatureId = 0x1004;
    public const byte GetStatusFunction = 1;

    public static DeviceStatus? ParseStatus(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 4) return null;
        int percent = payload[0];
        if (percent > 100) return null;

        // Charging status values: 0 discharging and 1 recharging are verified on a G502 X PLUS.
        // The rest are from Solaar and UNVERIFIED: 2 almost full, 3 full, 4 slow recharge, 5+ errors.
        bool charging = payload[2] is 1 or 2 or 4;
        return new DeviceStatus(percent, charging);
    }
}
