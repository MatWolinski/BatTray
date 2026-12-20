namespace Peritray.Core.Drivers;

/// <summary>One protocol or vendor implementation. Implementations must be read-only by default.</summary>
public interface IPeripheralDriver
{
    /// <summary>Human-readable device name for display.</summary>
    string Name { get; }

    /// <summary>Reads the current battery status, or returns null when the device is not reachable.</summary>
    Task<DeviceStatus?> ReadStatusAsync(CancellationToken cancellationToken = default);
}
