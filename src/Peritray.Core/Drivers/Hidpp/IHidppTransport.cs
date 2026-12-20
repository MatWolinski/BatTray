namespace Peritray.Core.Drivers.Hidpp;

/// <summary>Moves HID++ long reports to and from a device. Implemented over HID outside Core.</summary>
public interface IHidppTransport
{
    Task SendAsync(byte[] longReport, CancellationToken cancellationToken);

    /// <summary>Next incoming report, or null if none arrived within <paramref name="timeout"/>.</summary>
    Task<byte[]?> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
