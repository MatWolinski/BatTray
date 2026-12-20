using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Core.Tests;

public class HidppBatteryDriverTests
{
    // Frames captured from a G502 X PLUS on a Lightspeed receiver (slot 1); UnifiedBattery at index 6.
    private static byte[] Report(params byte[] bytes) => bytes.Concat(new byte[20 - bytes.Length]).ToArray();

    private static readonly byte[] FeatureReply = Report(0x11, 0x01, 0x00, 0x07, 0x06, 0x00, 0x03);
    private static readonly byte[] StatusReply = Report(0x11, 0x01, 0x06, 0x17, 0x35, 0x04, 0x00, 0x00);

    private sealed class FakeTransport(Func<byte[], byte[][]> respond) : IHidppTransport
    {
        private readonly Queue<byte[]> _incoming = new();
        public List<byte[]> Sent { get; } = new();

        public Task SendAsync(byte[] longReport, CancellationToken ct)
        {
            Sent.Add(longReport);
            foreach (var r in respond(longReport)) _incoming.Enqueue(r);
            return Task.CompletedTask;
        }

        public Task<byte[]?> ReceiveAsync(TimeSpan timeout, CancellationToken ct) =>
            Task.FromResult(_incoming.TryDequeue(out var r) ? r : null);
    }

    [Fact]
    public void ParseStatus_RealFrame_Is53PercentDischarging()
    {
        var parsed = HidppFrame.ParseCallReply(StatusReply, 1, 6, 1, 0x07);

        var status = UnifiedBattery.ParseStatus(((CallReply.Ok)parsed!).Payload);
        Assert.Equal(new DeviceStatus(53, false), status);
    }

    [Fact]
    public void ParseStatus_RealChargingFrame_Is53PercentCharging()
    {
        // Same mouse with the charging cable plugged in (status 1, external power 1).
        var reply = Report(0x11, 0x01, 0x06, 0x17, 0x35, 0x04, 0x01, 0x01);

        var parsed = HidppFrame.ParseCallReply(reply, 1, 6, 1, 0x07);

        Assert.Equal(new DeviceStatus(53, true), UnifiedBattery.ParseStatus(((CallReply.Ok)parsed!).Payload));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void ParseStatus_ChargingStatus(byte chargingByte, bool expected) =>
        Assert.Equal(expected, UnifiedBattery.ParseStatus(new byte[] { 80, 0x08, chargingByte, 1 })!.IsCharging);

    [Fact]
    public void ParseStatus_RejectsGarbage()
    {
        Assert.Null(UnifiedBattery.ParseStatus(new byte[] { 200, 0, 0, 0 }));
        Assert.Null(UnifiedBattery.ParseStatus(new byte[] { 50 }));
    }

    [Fact]
    public async Task ReadStatus_ResolvesFeatureThenReadsStatus_IgnoringNotifications()
    {
        var notification = Report(0x11, 0x01, 0x09, 0x10, 0x50);
        var transport = new FakeTransport(sent => sent[2] == 0x00
            ? new[] { FeatureReply }
            : new[] { notification, StatusReply });
        var driver = new HidppBatteryDriver(transport, 1, "G502 X PLUS");

        var status = await driver.ReadStatusAsync();

        Assert.Equal(new DeviceStatus(53, false), status);
        Assert.Equal(new byte[] { 0x11, 0x01, 0x00, 0x07, 0x10, 0x04 }, transport.Sent[0][..6]);
        Assert.Equal(new byte[] { 0x11, 0x01, 0x06, 0x17 }, transport.Sent[1][..4]);
    }

    [Fact]
    public async Task ReadStatus_CachesFeatureIndex()
    {
        var transport = new FakeTransport(sent => sent[2] == 0x00 ? new[] { FeatureReply } : new[] { StatusReply });
        var driver = new HidppBatteryDriver(transport, 1, "G502 X PLUS");

        await driver.ReadStatusAsync();
        await driver.ReadStatusAsync();

        Assert.Equal(3, transport.Sent.Count);   // 1 IRoot lookup + 2 status reads
    }

    [Fact]
    public async Task ReadStatus_NullWhenDeviceSilentOrFeatureMissing()
    {
        var silent = new HidppBatteryDriver(new FakeTransport(_ => Array.Empty<byte[]>()), 1, "x");
        var noBattery = new HidppBatteryDriver(
            new FakeTransport(_ => new[] { Report(0x11, 0x01, 0x00, 0x07, 0x00) }), 1, "x");

        Assert.Null(await silent.ReadStatusAsync());
        Assert.Null(await noBattery.ReadStatusAsync());
    }
}
