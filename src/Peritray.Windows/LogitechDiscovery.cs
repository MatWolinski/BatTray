using HidSharp;
using Peritray.Core;
using Peritray.Core.Drivers;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Windows;

/// <summary>
/// Finds a Logitech HID++ interface where device index 1 answers with a battery status. Covers both the
/// Lightspeed receiver and the mouse in wired mode (they enumerate as different devices).
/// Only read-only HID++ requests are sent.
/// </summary>
internal static class LogitechDiscovery
{
    private const int VendorId = 0x046D;
    private const byte DeviceIndex = 1;

    public sealed record Found(
        IPeripheralDriver Driver, IDisposable Connection, DeviceStatus Status, string Name, DeviceKind Kind);

    public static async Task<Found?> FindAsync()
    {
        foreach (var device in DeviceList.Local.GetHidDevices(VendorId).Where(HasLongOutputReport))
        {
            HidppHidTransport? transport = null;
            try
            {
                transport = new HidppHidTransport(device);
                var session = new HidppSession(transport, DeviceIndex);
                var driver = new HidppBatteryDriver(session, device.GetProductName());
                var status = await driver.ReadStatusAsync();
                if (status is null)
                {
                    transport.Dispose();
                    continue;
                }

                // The receiver's own product name ("USB Receiver") is useless; ask the device who it is.
                var info = await HidppDeviceInfo.ReadAsync(session);
                return new Found(driver, transport, status, info.Name ?? device.GetProductName(), info.Kind);
            }
            catch (Exception)
            {
                // Could not open (in use) or read: try the next interface.
            }
            transport?.Dispose();
        }
        return null;
    }

    private static bool HasLongOutputReport(HidDevice device)
    {
        try { return device.GetReportDescriptor().OutputReports.Any(r => r.ReportID == HidppRoot.LongReportId); }
        catch (Exception) { return false; }
    }
}
