namespace Peritray.Core.Drivers.Hidpp;

/// <summary>Reads battery status over HID++ 2.0 UnifiedBattery (0x1004). Sends read-only requests only.</summary>
public sealed class HidppBatteryDriver : IPeripheralDriver
{
    private readonly HidppSession _session;

    public HidppBatteryDriver(IHidppTransport transport, byte deviceIndex, string name)
        : this(new HidppSession(transport, deviceIndex), name)
    {
    }

    public HidppBatteryDriver(HidppSession session, string name)
    {
        _session = session;
        Name = name;
    }

    public string Name { get; }

    public async Task<DeviceStatus?> ReadStatusAsync(CancellationToken cancellationToken = default)
    {
        if (await _session.GetFeatureIndexAsync(UnifiedBattery.FeatureId, cancellationToken) is not byte index)
            return null;

        var payload = await _session.CallAsync(index, UnifiedBattery.GetStatusFunction, ct: cancellationToken);
        return payload is null ? null : UnifiedBattery.ParseStatus(payload);
    }
}
