namespace Peritray.Core.Drivers.Hidpp;

public enum GetFeatureOutcome
{
    /// <summary>The device implements the feature at <see cref="GetFeatureReply.FeatureIndex"/>.</summary>
    Supported,
    /// <summary>The device answered, but does not implement the feature.</summary>
    NotSupported,
    /// <summary>The device (or receiver) answered with a HID++ error code.</summary>
    Error,
}

public sealed record GetFeatureReply(
    GetFeatureOutcome Outcome,
    byte FeatureIndex = 0,
    byte FeatureType = 0,
    byte Version = 0,
    byte ErrorCode = 0);

/// <summary>
/// HID++ 2.0 IRoot (feature 0x0000) function 0, GetFeature: maps a feature ID to the index
/// the device uses for it. The request only asks a question; it changes nothing on the device.
/// </summary>
public static class HidppRoot
{
    public const byte LongReportId = 0x11;
    public const int LongReportLength = 20;

    private const byte Hidpp1ErrorMarker = 0x8F;
    private const byte Hidpp2ErrorMarker = 0xFF;

    public static byte[] BuildGetFeature(byte deviceIndex, ushort featureId, byte softwareId)
    {
        var frame = new byte[LongReportLength];
        frame[0] = LongReportId;
        frame[1] = deviceIndex;
        frame[2] = 0x00;                       // IRoot is always at feature index 0
        frame[3] = (byte)(softwareId & 0x0F);  // function 0 (GetFeature) in the high nibble
        frame[4] = (byte)(featureId >> 8);
        frame[5] = (byte)featureId;
        return frame;
    }

    /// <summary>Returns null when the report is not the answer to this request (e.g. a notification).</summary>
    public static GetFeatureReply? ParseGetFeatureReply(
        ReadOnlySpan<byte> report, byte deviceIndex, ushort featureId, byte softwareId)
    {
        if (report.Length < 7) return null;
        if (report[0] is not (0x10 or 0x11 or 0x12)) return null;
        if (report[1] != deviceIndex) return null;

        byte sw = (byte)(softwareId & 0x0F);

        if (report[2] is Hidpp1ErrorMarker or Hidpp2ErrorMarker)
        {
            // Error frames echo the request's feature index (0) and function/software byte.
            if (report[3] != 0x00 || report[4] != sw) return null;
            return new GetFeatureReply(GetFeatureOutcome.Error, ErrorCode: report[5]);
        }

        if (report[2] != 0x00 || report[3] != sw) return null;

        byte index = report[4];
        // IRoot itself legitimately reports index 0; for any other feature 0 means "not present".
        bool supported = index != 0 || featureId == 0x0000;
        return new GetFeatureReply(
            supported ? GetFeatureOutcome.Supported : GetFeatureOutcome.NotSupported,
            index, report[5], report[6]);
    }
}
