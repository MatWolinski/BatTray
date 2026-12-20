using HidSharp;
using Peritray.Core;

namespace Peritray.Windows;

/// <summary>
/// Decides which icon a Bluetooth device gets. Windows does not say whether a paired device is a keyboard or a
/// mouse, so find its HID interfaces and read their usage. The match is by Bluetooth address, because a
/// Bluetooth HID device often has an empty product name; a same-name match and then a guess from the name
/// are the fallbacks.
/// </summary>
internal static class DeviceKindLookup
{
    private const uint Keyboard = 0x00010006, Mouse = 0x00010002;

    public static DeviceKind For(string name, string? bluetoothAddress)
    {
        try
        {
            var hid = DeviceList.Local.GetHidDevices().ToList();
            var matches = bluetoothAddress is null
                ? new List<HidDevice>()
                : hid.Where(d => d.DevicePath.Contains(bluetoothAddress, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
                matches = hid.Where(d => string.Equals(Safe(d.GetProductName), name, StringComparison.OrdinalIgnoreCase)).ToList();

            var kinds = matches.SelectMany(Usages).ToList();

            if (kinds.Contains(Keyboard)) return DeviceKind.Keyboard;   // keyboards often also declare a mouse
            if (kinds.Contains(Mouse)) return DeviceKind.Mouse;
        }
        catch (Exception)
        {
            // HID enumeration is only a hint; fall through to the name.
        }
        return DeviceKindGuesser.FromName(name);
    }

    private static IEnumerable<uint> Usages(HidDevice device)
    {
        try
        {
            return device.GetReportDescriptor().DeviceItems
                .SelectMany(item => item.Usages.GetAllValues())
                .ToList();
        }
        catch (Exception)
        {
            return Array.Empty<uint>();
        }
    }

    private static string Safe(Func<string> get)
    {
        try { return get(); } catch (Exception) { return ""; }
    }
}
