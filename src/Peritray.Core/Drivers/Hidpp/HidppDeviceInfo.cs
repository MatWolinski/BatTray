namespace Peritray.Core.Drivers.Hidpp;

public enum DeviceKind { Unknown, Keyboard, Mouse, Headset, Other }

/// <summary>Name and kind a HID++ device reports about itself (feature 0x0005, DeviceNameType).</summary>
public sealed record HidppDeviceInfo(string? Name, DeviceKind Kind)
{
    public const ushort FeatureId = 0x0005;
    private const byte GetCountFunction = 0, GetNameFunction = 1, GetTypeFunction = 2;

    /// <summary>Never throws on a silent device: missing parts come back as null / Unknown.</summary>
    public static async Task<HidppDeviceInfo> ReadAsync(HidppSession session, CancellationToken ct = default)
    {
        if (await session.GetFeatureIndexAsync(FeatureId, ct) is not byte index)
            return new HidppDeviceInfo(null, DeviceKind.Unknown);

        string? name = null;
        if (await session.CallAsync(index, GetCountFunction, ct: ct) is { } count && count[0] > 0)
        {
            int length = count[0];
            var chars = new List<byte>(length);
            while (chars.Count < length)
            {
                // GetDeviceName(charIndex) returns up to 16 characters starting at charIndex.
                var part = await session.CallAsync(index, GetNameFunction, new[] { (byte)chars.Count }, ct);
                if (part is null) break;
                chars.AddRange(part);
            }
            if (chars.Count >= length)
                name = System.Text.Encoding.ASCII.GetString(chars.ToArray(), 0, length).Trim();
        }

        var kind = DeviceKind.Unknown;
        if (await session.CallAsync(index, GetTypeFunction, ct: ct) is { } type)
            kind = KindFromHidppType(type[0]);

        return new HidppDeviceInfo(string.IsNullOrEmpty(name) ? null : name, kind);
    }

    // Type codes are from the HID++ 2.0 spec as remembered from Solaar and are UNVERIFIED on hardware.
    private static DeviceKind KindFromHidppType(byte type) => type switch
    {
        0 => DeviceKind.Keyboard,
        3 or 5 => DeviceKind.Mouse,       // mouse, trackball
        8 => DeviceKind.Headset,
        _ => DeviceKind.Other,
    };
}
