namespace Peritray.Core.Drivers.Hidpp;

public abstract record CallReply
{
    /// <summary>Successful answer; <see cref="Payload"/> holds the 16 parameter bytes.</summary>
    public sealed record Ok(byte[] Payload) : CallReply;
    /// <summary>HID++ 1.0 or 2.0 error frame.</summary>
    public sealed record Error(byte Code) : CallReply;
}

/// <summary>Generic HID++ 2.0 long request/reply framing for an already-resolved feature index.</summary>
public static class HidppFrame
{
    public static byte[] BuildCall(byte deviceIndex, byte featureIndex, byte function, byte softwareId,
        ReadOnlySpan<byte> parameters = default)
    {
        var frame = new byte[HidppRoot.LongReportLength];
        frame[0] = HidppRoot.LongReportId;
        frame[1] = deviceIndex;
        frame[2] = featureIndex;
        frame[3] = (byte)(((function & 0x0F) << 4) | (softwareId & 0x0F));
        parameters.CopyTo(frame.AsSpan(4));
        return frame;
    }

    /// <summary>Returns null when the report is not the answer to this request (e.g. a notification).</summary>
    public static CallReply? ParseCallReply(
        ReadOnlySpan<byte> report, byte deviceIndex, byte featureIndex, byte function, byte softwareId)
    {
        if (report.Length < HidppRoot.LongReportLength) return null;
        if (report[0] is not (0x10 or 0x11 or 0x12)) return null;
        if (report[1] != deviceIndex) return null;

        byte functionAndSw = (byte)(((function & 0x0F) << 4) | (softwareId & 0x0F));

        if (report[2] is 0x8F or 0xFF)
        {
            if (report[3] != featureIndex || report[4] != functionAndSw) return null;
            return new CallReply.Error(report[5]);
        }

        if (report[2] != featureIndex || report[3] != functionAndSw) return null;
        return new CallReply.Ok(report[4..HidppRoot.LongReportLength].ToArray());
    }
}
