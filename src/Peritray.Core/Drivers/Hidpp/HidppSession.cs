namespace Peritray.Core.Drivers.Hidpp;

/// <summary>Request/reply exchange with one HID++ 2.0 device. Sends read-only questions only.</summary>
public sealed class HidppSession
{
    private const byte SoftwareId = 0x07;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(800);

    private readonly IHidppTransport _transport;
    private readonly byte _deviceIndex;
    private readonly Dictionary<ushort, byte> _featureIndexes = new();

    public HidppSession(IHidppTransport transport, byte deviceIndex)
    {
        _transport = transport;
        _deviceIndex = deviceIndex;
    }

    /// <summary>
    /// Feature indexes differ per device and firmware, so they are resolved through IRoot and cached.
    /// Returns null when the device does not implement the feature or does not answer.
    /// </summary>
    public async Task<byte?> GetFeatureIndexAsync(ushort featureId, CancellationToken ct = default)
    {
        if (_featureIndexes.TryGetValue(featureId, out byte cached)) return cached;

        var frame = HidppRoot.BuildGetFeature(_deviceIndex, featureId, SoftwareId);
        var reply = await ExchangeAsync(frame,
            r => HidppRoot.ParseGetFeatureReply(r, _deviceIndex, featureId, SoftwareId), ct);

        if (reply is not { Outcome: GetFeatureOutcome.Supported }) return null;
        _featureIndexes[featureId] = reply.FeatureIndex;
        return reply.FeatureIndex;
    }

    /// <summary>Returns the 16 payload bytes of the answer, or null on error or silence.</summary>
    public async Task<byte[]?> CallAsync(byte featureIndex, byte function,
        ReadOnlyMemory<byte> parameters = default, CancellationToken ct = default)
    {
        var frame = HidppFrame.BuildCall(_deviceIndex, featureIndex, function, SoftwareId, parameters.Span);
        var reply = await ExchangeAsync(frame,
            r => HidppFrame.ParseCallReply(r, _deviceIndex, featureIndex, function, SoftwareId), ct);
        return (reply as CallReply.Ok)?.Payload;
    }

    private async Task<T?> ExchangeAsync<T>(byte[] request, Func<byte[], T?> parse, CancellationToken ct)
        where T : class
    {
        await _transport.SendAsync(request, ct);

        var deadline = DateTime.UtcNow + ReplyTimeout;
        while (DateTime.UtcNow < deadline)
        {
            var report = await _transport.ReceiveAsync(deadline - DateTime.UtcNow, ct);
            if (report is null) return null;
            var parsed = parse(report);
            if (parsed is not null) return parsed;   // anything else is a notification: keep waiting
        }
        return null;
    }
}
