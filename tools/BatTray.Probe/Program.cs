using HidSharp;

if (args.Contains("--hidpp"))
{
    HidppProbe.Run();
    return;
}

// Default mode is READ-ONLY: enumerates HID devices only. It opens nothing and sends nothing.
// The opt-in --hidpp mode sends only IRoot.GetFeature questions (see HidppProbe.cs).
// Serial numbers and device paths are deliberately not printed (they are personal identifiers).
Console.WriteLine("VID:PID   UsagePage:Usage  In/Out/Feat  Product (Manufacturer)");

foreach (var device in DeviceList.Local.GetHidDevices().OrderBy(d => d.VendorID).ThenBy(d => d.ProductID))
{
    string usage = "?";
    try
    {
        var usages = device.GetReportDescriptor().DeviceItems
            .SelectMany(i => i.Usages.GetAllValues().Select(u => (i, u)))
            .Select(x => $"{x.u >> 16:X4}:{x.u & 0xFFFF:X4}")
            .Distinct();
        usage = string.Join(",", usages);
    }
    catch (Exception) { /* some interfaces have no readable descriptor */ }

    string Safe(Func<string> get) { try { return get(); } catch (Exception) { return "?"; } }

    Console.WriteLine(
        $"{device.VendorID:X4}:{device.ProductID:X4}  {usage,-15}  " +
        $"{device.GetMaxInputReportLength()}/{device.GetMaxOutputReportLength()}/{device.GetMaxFeatureReportLength()}  " +
        $"{Safe(device.GetProductName)} ({Safe(device.GetManufacturer)})");
}
