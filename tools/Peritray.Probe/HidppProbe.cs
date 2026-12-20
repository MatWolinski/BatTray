using HidSharp;
using Peritray.Core.Drivers.Hidpp;

/// <summary>
/// Opt-in HID++ probe (--hidpp). The only thing it ever sends is IRoot.GetFeature
/// (feature 0x0000, function 0), a question about which feature index the device uses.
/// It never sends any other command and never changes a setting.
/// </summary>
static class HidppProbe
{
    const int LogitechVendorId = 0x046D;
    const byte SoftwareId = 0x07;
    static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(800);

    // Feature IDs we ask about: battery candidates plus identification helpers.
    static readonly (ushort Id, string Name)[] Features =
    {
        (0x0001, "FeatureSet"),
        (0x0003, "DeviceFwVersion"),
        (0x0005, "DeviceNameType"),
        (0x1000, "BatteryLevelStatus"),
        (0x1001, "BatteryVoltage"),
        (0x1004, "UnifiedBattery"),
    };

    // 1..6 = devices paired to a receiver, 0xFF = the receiver itself / a directly connected device.
    static readonly byte[] DeviceIndexes = { 1, 2, 3, 4, 5, 6, 0xFF };

    public static void Run()
    {
        Console.WriteLine("HID++ probe: sends only IRoot.GetFeature (read-only question) to Logitech interfaces.");
        Console.WriteLine("Close Logitech G HUB first if opening fails. Output contains no serials or paths.\n");

        var interfaces = DeviceList.Local.GetHidDevices(LogitechVendorId)
            .Where(d => HasLongOutputReport(d))
            .OrderBy(d => d.ProductID)
            .ToList();

        if (interfaces.Count == 0)
        {
            Console.WriteLine("No Logitech HID++ interface (output report 0x11) found.");
            return;
        }

        foreach (var device in interfaces)
        {
            Console.WriteLine($"== {device.VendorID:X4}:{device.ProductID:X4}  {Safe(device.GetProductName)}");
            HidStream stream;
            try
            {
                stream = device.Open();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   cannot open: {ex.GetType().Name}");
                continue;
            }

            using (stream)
            {
                stream.ReadTimeout = (int)ReplyTimeout.TotalMilliseconds;
                stream.WriteTimeout = 1000;
                foreach (byte index in DeviceIndexes)
                    ProbeDevice(stream, device.GetMaxOutputReportLength(), index);
            }
        }
    }

    static void ProbeDevice(HidStream stream, int outputLength, byte deviceIndex)
    {
        // IRoot ping first: if the slot is empty or asleep we skip it quickly.
        var root = Ask(stream, outputLength, deviceIndex, 0x0000);
        if (root is null)
        {
            Console.WriteLine($"   index 0x{deviceIndex:X2}: no answer");
            return;
        }
        if (root.Outcome == GetFeatureOutcome.Error)
        {
            Console.WriteLine($"   index 0x{deviceIndex:X2}: error 0x{root.ErrorCode:X2}");
            return;
        }

        Console.WriteLine($"   index 0x{deviceIndex:X2}: HID++ 2.0 device answered");
        foreach (var (id, name) in Features)
        {
            var reply = Ask(stream, outputLength, deviceIndex, id);
            string result = reply switch
            {
                null => "no answer",
                { Outcome: GetFeatureOutcome.Supported } r => $"supported, feature index 0x{r.FeatureIndex:X2}, version {r.Version}",
                { Outcome: GetFeatureOutcome.NotSupported } => "not supported",
                var r => $"error 0x{r.ErrorCode:X2}",
            };
            Console.WriteLine($"      0x{id:X4} {name,-20} {result}");
        }
    }

    static GetFeatureReply? Ask(HidStream stream, int outputLength, byte deviceIndex, ushort featureId)
    {
        var frame = HidppRoot.BuildGetFeature(deviceIndex, featureId, SoftwareId);
        var buffer = new byte[Math.Max(outputLength, frame.Length)];
        frame.CopyTo(buffer, 0);

        try
        {
            stream.Write(buffer);
        }
        catch (Exception)
        {
            return null;
        }

        var deadline = DateTime.UtcNow + ReplyTimeout;
        var input = new byte[Math.Max(64, outputLength)];
        while (DateTime.UtcNow < deadline)
        {
            int read;
            try { read = stream.Read(input); }
            catch (TimeoutException) { return null; }
            catch (Exception) { return null; }

            var reply = HidppRoot.ParseGetFeatureReply(input.AsSpan(0, read), deviceIndex, featureId, SoftwareId);
            if (reply is not null) return reply;   // anything else is a notification: keep waiting
        }
        return null;
    }

    static bool HasLongOutputReport(HidDevice d)
    {
        try { return d.GetReportDescriptor().OutputReports.Any(r => r.ReportID == HidppRoot.LongReportId); }
        catch (Exception) { return false; }
    }

    static string Safe(Func<string> get) { try { return get(); } catch (Exception) { return "?"; } }
}
