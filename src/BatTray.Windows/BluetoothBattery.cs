using System.Runtime.InteropServices;
using System.Text;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>
/// Battery level of paired Bluetooth devices, as cached by Windows in a device property. Read-only: nothing is
/// sent to any device. The property key is not officially documented (it is the one community scripts use),
/// so a device simply does not show up here if Windows has no value for it.
/// </summary>
/// <remarks>
/// The value is not always on the device node: a headset's battery sits on its "Hands-Free AG" node, whose class
/// is System, so every node under the Bluetooth enumerators is read, whatever its class.
/// </remarks>
internal static class BluetoothBattery
{
    private static readonly string[] Enumerators = { "BTHENUM", "BTHLE" };
    private static readonly DevPropKey Battery = new(new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2);
    private static readonly DevPropKey Connected = new(new Guid("83da6326-97a6-4088-9453-a1923f573b29"), 15);
    private static readonly DevPropKey FriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly DevPropKey DeviceDesc = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 2);

    private const uint DigcfPresent = 0x2, DigcfAllClasses = 0x4;

    /// <summary>One reading per connected Bluetooth device that has a battery value. Never throws.</summary>
    public static IReadOnlyList<BluetoothBatteryReading> ReadAll()
    {
        try
        {
            var nodes = new List<BluetoothNode>();
            foreach (var enumerator in Enumerators) CollectNodes(enumerator, nodes);
            return BluetoothBatteryNodes.Aggregate(nodes);
        }
        catch (Exception)
        {
            return Array.Empty<BluetoothBatteryReading>();
        }
    }

    private static void CollectNodes(string enumerator, List<BluetoothNode> nodes)
    {
        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero, DigcfPresent | DigcfAllClasses);
        if (set == new IntPtr(-1)) return;

        try
        {
            for (uint i = 0; ; i++)
            {
                var info = new DevInfoData { Size = (uint)Marshal.SizeOf<DevInfoData>() };
                if (!SetupDiEnumDeviceInfo(set, i, ref info)) break;

                var id = new StringBuilder(512);
                if (!SetupDiGetDeviceInstanceIdW(set, ref info, id, (uint)id.Capacity, out _)) continue;

                string? name = ReadString(set, ref info, FriendlyName) ?? ReadString(set, ref info, DeviceDesc);
                int? connected = ReadByte(set, ref info, Connected);   // a DEVPROP boolean: 0 is false
                nodes.Add(new BluetoothNode(id.ToString(), name, ReadByte(set, ref info, Battery),
                    connected is null ? null : connected != 0));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    private static int? ReadByte(IntPtr set, ref DevInfoData info, DevPropKey key)
    {
        var buffer = new byte[8];
        return SetupDiGetDevicePropertyW(set, ref info, ref key, out _, buffer, (uint)buffer.Length, out _, 0)
            ? buffer[0]
            : null;
    }

    private static string? ReadString(IntPtr set, ref DevInfoData info, DevPropKey key)
    {
        var buffer = new byte[1024];
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out _, buffer, (uint)buffer.Length, out uint needed, 0))
            return null;
        int bytes = (int)Math.Min(needed, (uint)buffer.Length);
        return Encoding.Unicode.GetString(buffer, 0, bytes).TrimEnd('\0');
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey
    {
        public Guid Id;
        public uint Pid;
        public DevPropKey(Guid id, uint pid) { Id = id; Pid = pid; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevInfoData
    {
        public uint Size;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DevInfoData info);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DevInfoData info, StringBuilder id, uint size, out uint required);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DevInfoData info, ref DevPropKey key,
        out uint propertyType, byte[] buffer, uint bufferSize, out uint requiredSize, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
