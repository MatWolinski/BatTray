using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Peritray.Windows;

/// <summary>
/// Battery level of paired Bluetooth devices, as cached by Windows in a device property. Read-only: nothing is
/// sent to any device. The property key is not officially documented (it is the one community scripts use),
/// so a device simply does not show up here if Windows has no value for it.
/// </summary>
internal static class BluetoothBattery
{
    /// <param name="Address">The 12-hex-digit Bluetooth address, used only to match the device with its HID
    /// interfaces in memory. It is personal data: never display, log or store it.</param>
    public sealed record Reading(string Name, int Percent, string? Address);

    private static readonly Guid BluetoothClass = new("e0cbf06c-cd8b-4647-bb8a-263b43f0f974");
    private static readonly DevPropKey Battery = new(new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2);
    private static readonly DevPropKey FriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly DevPropKey DeviceDesc = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 2);

    private const uint DigcfPresent = 0x2;

    /// <summary>Present Bluetooth devices that currently have a battery value. Never throws.</summary>
    public static IReadOnlyList<Reading> ReadAll()
    {
        var result = new List<Reading>();
        var classGuid = BluetoothClass;
        IntPtr set = SetupDiGetClassDevsW(ref classGuid, null, IntPtr.Zero, DigcfPresent);
        if (set == new IntPtr(-1)) return result;

        try
        {
            for (uint i = 0; ; i++)
            {
                var info = new DevInfoData { Size = (uint)Marshal.SizeOf<DevInfoData>() };
                if (!SetupDiEnumDeviceInfo(set, i, ref info)) break;

                if (ReadBytes(set, ref info, Battery, 1) is not { } value) continue;
                int percent = value[0];
                if (percent > 100) continue;

                string? name = ReadString(set, ref info, FriendlyName) ?? ReadString(set, ref info, DeviceDesc);
                if (!string.IsNullOrWhiteSpace(name)) result.Add(new Reading(name.Trim(), percent, ReadAddress(set, ref info)));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return result;
    }

    private static string? ReadAddress(IntPtr set, ref DevInfoData info)
    {
        // Instance IDs look like BTHLE\DEV_<12 hex digits>\...; the same digits appear in the paths of the
        // device's HID interfaces.
        var id = new StringBuilder(512);
        if (!SetupDiGetDeviceInstanceIdW(set, ref info, id, (uint)id.Capacity, out _)) return null;
        var match = Regex.Match(id.ToString(), "DEV_([0-9A-Fa-f]{12})");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static byte[]? ReadBytes(IntPtr set, ref DevInfoData info, DevPropKey key, int size)
    {
        var buffer = new byte[Math.Max(size, 8)];
        return SetupDiGetDevicePropertyW(set, ref info, ref key, out _, buffer, (uint)buffer.Length, out _, 0)
            ? buffer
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
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, string? enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DevInfoData info);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DevInfoData info, ref DevPropKey key,
        out uint propertyType, byte[] buffer, uint bufferSize, out uint requiredSize, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DevInfoData info, StringBuilder id, uint size, out uint required);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
