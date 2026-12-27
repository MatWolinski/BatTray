namespace BatTray.Core.Tests;

public class BluetoothBatteryNodesTests
{
    // Made-up addresses; the shapes of the IDs follow what Windows uses.
    private const string LeDevice = @"BTHLE\DEV_AABBCCDDEEFF\7&1A2B3C4D&0&AABBCCDDEEFF";
    private const string ClassicDevice = @"BTHENUM\DEV_112233445566\8&1A2B3C4D&0&BLUETOOTHDEVICE_112233445566";
    private const string HandsFree =
        @"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_VID&0001000A_PID&0001\9&1A2B3C4D&0&112233445566_C00000000";
    private const string Avrcp =
        @"BTHENUM\{0000110E-0000-1000-8000-00805F9B34FB}_VID&0001000A_PID&0001\9&1A2B3C4D&0&112233445566_C00000000";

    [Theory]
    [InlineData(LeDevice, "AABBCCDDEEFF")]
    [InlineData(ClassicDevice, "112233445566")]
    [InlineData(HandsFree, "112233445566")]   // not the GUID's trailing 00805F9B34FB
    [InlineData(@"USB\VID_046D&PID_C547\5&1A2B3C4D&0&2", null)]
    [InlineData("", null)]
    public void ExtractAddress(string instanceId, string? expected) =>
        Assert.Equal(expected, BluetoothBatteryNodes.ExtractAddress(instanceId));

    [Fact]
    public void Aggregate_BatteryOnDeviceNode_LikeAKeyboard()
    {
        var readings = BluetoothBatteryNodes.Aggregate(new[] { new BluetoothNode(LeDevice, "AULA F75Max-3", 88) });

        Assert.Equal(new[] { new BluetoothBatteryReading("AULA F75Max-3", 88, "AABBCCDDEEFF") }, readings);
    }

    [Fact]
    public void Aggregate_BatteryOnHandsFreeNode_UsesTheDeviceNodeName_LikeAHeadset()
    {
        var readings = BluetoothBatteryNodes.Aggregate(new[]
        {
            new BluetoothNode(ClassicDevice, "MOMENTUM 4", null),
            new BluetoothNode(Avrcp, "MOMENTUM 4 Avrcp Transport", null),
            new BluetoothNode(HandsFree, "MOMENTUM 4 Hands-Free AG", 100),
        });

        Assert.Equal(new[] { new BluetoothBatteryReading("MOMENTUM 4", 100, "112233445566") }, readings);
    }

    [Fact]
    public void Aggregate_KeepsDevicesSeparate_AndSkipsOnesWithoutBattery()
    {
        var readings = BluetoothBatteryNodes.Aggregate(new[]
        {
            new BluetoothNode(LeDevice, "AULA F75Max-3", 88),
            new BluetoothNode(ClassicDevice, "MOMENTUM 4", null),
            new BluetoothNode(@"BTHLE\DEV_FFEEDDCCBBAA\7&1A2B3C4D&0&FFEEDDCCBBAA", "Mouse", null),
        });

        Assert.Equal(new[] { "AULA F75Max-3" }, readings.Select(r => r.Name));
    }

    [Fact]
    public void Aggregate_IgnoresImpossibleBatteryValues() =>
        Assert.Empty(BluetoothBatteryNodes.Aggregate(new[] { new BluetoothNode(LeDevice, "X", 200) }));

    [Fact]
    public void Aggregate_SkipsADisconnectedDevice_ThoughWindowsKeepsItsBattery() =>
        Assert.Empty(BluetoothBatteryNodes.Aggregate(new[] { new BluetoothNode(LeDevice, "AULA F75Max-3", 88, false) }));

    [Fact]
    public void Aggregate_DeviceNodeDecidesWhetherAHeadsetIsConnected()
    {
        BluetoothNode[] Headset(bool connected) => new[]
        {
            new BluetoothNode(ClassicDevice, "MOMENTUM 4", null, connected),
            new BluetoothNode(HandsFree, "MOMENTUM 4 Hands-Free AG", 100),
        };

        Assert.Single(BluetoothBatteryNodes.Aggregate(Headset(true)));
        Assert.Empty(BluetoothBatteryNodes.Aggregate(Headset(false)));
    }
}
