using System.Text.RegularExpressions;

namespace BatTray.Core;

/// <summary>One Windows device node under a Bluetooth enumerator, with the battery value it carries (if any).</summary>
/// <param name="Connected">Null when Windows says nothing about the node's connection.</param>
public sealed record BluetoothNode(string InstanceId, string? Name, int? Battery, bool? Connected = null);

/// <param name="Address">12 hex digits. Personal data: used only to match the device in memory.</param>
public sealed record BluetoothBatteryReading(string Name, int Percent, string Address);

/// <summary>
/// Turns Windows' Bluetooth device nodes into one battery reading per physical device. A single headset or
/// keyboard has several nodes (the device itself, Hands-Free, AVRCP, ...); the battery value may sit on any of
/// them, while the friendly name that users know sits on the device node.
/// </summary>
public static class BluetoothBatteryNodes
{
    private static readonly Regex Guids = new(@"\{[^}]*\}", RegexOptions.Compiled);
    private static readonly Regex Address = new(@"(?<![0-9A-Fa-f])[0-9A-Fa-f]{12}(?![0-9A-Fa-f])", RegexOptions.Compiled);
    private static readonly Regex DeviceNode = new(@"^(BTHENUM|BTHLE)\\DEV_", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The Bluetooth address in an instance ID, or null. GUIDs are removed first: their last group is
    /// also 12 hex digits and would be mistaken for an address.</summary>
    public static string? ExtractAddress(string instanceId)
    {
        var match = Address.Match(Guids.Replace(instanceId, ""));
        return match.Success ? match.Value.ToUpperInvariant() : null;
    }

    public static IReadOnlyList<BluetoothBatteryReading> Aggregate(IEnumerable<BluetoothNode> nodes)
    {
        var result = new List<BluetoothBatteryReading>();
        var byAddress = nodes
            .Select(n => (Node: n, Address: ExtractAddress(n.InstanceId)))
            .Where(x => x.Address is not null)
            .GroupBy(x => x.Address!);

        foreach (var group in byAddress)
        {
            var withBattery = group.Select(x => x.Node)
                .FirstOrDefault(n => n.Battery is >= 0 and <= 100);
            if (withBattery is null) continue;

            var deviceNode = group.Select(x => x.Node)
                .FirstOrDefault(n => DeviceNode.IsMatch(n.InstanceId) && !string.IsNullOrWhiteSpace(n.Name));
            // Windows keeps the last battery value of a paired device after it disconnects.
            if (deviceNode?.Connected == false) continue;

            string? name = (deviceNode ?? withBattery).Name;
            if (string.IsNullOrWhiteSpace(name)) continue;

            result.Add(new BluetoothBatteryReading(name.Trim(), withBattery.Battery!.Value, group.Key));
        }
        return result;
    }
}
