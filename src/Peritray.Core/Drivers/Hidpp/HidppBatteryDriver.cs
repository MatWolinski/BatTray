namespace Peritray.Core.Drivers.Hidpp;

/// <summary>Reads battery status over HID++ 2.0 UnifiedBattery (0x1004). Sends read-only requests only.</summary>
public sealed class HidppBatteryDriver : IPeripheralDriver
{
    private const byte SoftwareId = 0x07;
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(800);

    private readonly IHidppTransport _transport;
    private readonly byte _deviceIndex;
    private byte? _batteryFeatureIndex;

    public HidppBatteryDriver(IHidppTransport transport, byte deviceIndex, string name)
    {
        _transport = transport;
        _deviceIndex = deviceIndex;
        Name = name;
    }

    public string Name { get; }

    public async Task<DeviceStatus?> ReadStatusAsync(CancellationToken cancellationToken = default)
    {
        // Feature indexes differ per device and firmware, so resolve through IRoot (and cache).
        _batteryFeatureIndex ??= await ResolveBatteryIndexAsync(cancellationToken);
        if (_batteryFeatureIndex is not byte index) return null;

        var frame = HidppFrame.BuildCall(_deviceIndex, index, UnifiedBattery.GetStatusFunction, SoftwareId);
        var reply = await ExchangeAsync(frame,
            r => HidppFrame.ParseCallReply(r, _deviceIndex, index, UnifiedBattery.GetStatusFunction, SoftwareId),
            cancellationToken);

        return reply is CallReply.Ok ok ? UnifiedBattery.ParseStatus(ok.Payload) : null;
    }

    private async Task<byte?> ResolveBatteryIndexAsync(CancellationToken ct)
    {
        var frame = HidppRoot.BuildGetFeature(_deviceIndex, UnifiedBattery.FeatureId, SoftwareId);
        var reply = await ExchangeAsync(frame,
            r => HidppRoot.ParseGetFeatureReply(r, _deviceIndex, UnifiedBattery.FeatureId, SoftwareId), ct);
        return reply is { Outcome: GetFeatureOutcome.Supported } ? reply.FeatureIndex : null;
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
