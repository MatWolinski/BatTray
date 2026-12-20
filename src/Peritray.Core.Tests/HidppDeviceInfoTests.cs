using System.Text;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Core.Tests;

public class HidppDeviceInfoTests
{
    // Frames are built by hand to match what the probe printed for a G502 X PLUS
    // (name 'G502 X PLUS', DeviceNameType at feature index 3). Not raw captures; the type code is assumed.
    private static byte[] Report(params byte[] bytes) => bytes.Concat(new byte[20 - bytes.Length]).ToArray();

    private sealed class FakeDevice(string name, byte type, bool hasNameFeature = true) : IHidppTransport
    {
        private readonly Queue<byte[]> _incoming = new();
        public int Sent;

        public Task SendAsync(byte[] f, CancellationToken ct)
        {
            Sent++;
            byte sw = (byte)(f[3] & 0x0F);
            if (f[2] == 0x00)   // IRoot.GetFeature
                _incoming.Enqueue(hasNameFeature && f[4] == 0x00 && f[5] == 0x05
                    ? Report(0x11, 1, 0, sw, 3, 0, 0)
                    : Report(0x11, 1, 0, sw, 0, 0, 0));
            else if (f[2] == 3 && f[3] >> 4 == 0)
                _incoming.Enqueue(Report(0x11, 1, 3, f[3], (byte)name.Length));
            else if (f[2] == 3 && f[3] >> 4 == 1)
            {
                var chunk = Encoding.ASCII.GetBytes(name)[f[4]..].Take(16).ToArray();
                _incoming.Enqueue(Report(new byte[] { 0x11, 1, 3, f[3] }.Concat(chunk).ToArray()));
            }
            else if (f[2] == 3 && f[3] >> 4 == 2)
                _incoming.Enqueue(Report(0x11, 1, 3, f[3], type));
            return Task.CompletedTask;
        }

        public Task<byte[]?> ReceiveAsync(TimeSpan t, CancellationToken ct) =>
            Task.FromResult(_incoming.TryDequeue(out var r) ? r : null);
    }

    [Fact]
    public async Task ReadAsync_ReturnsNameAndMouseKind()
    {
        var info = await HidppDeviceInfo.ReadAsync(new HidppSession(new FakeDevice("G502 X PLUS", 3), 1));

        Assert.Equal(new HidppDeviceInfo("G502 X PLUS", DeviceKind.Mouse), info);
    }

    [Fact]
    public async Task ReadAsync_LongNameNeedsSecondChunk()
    {
        const string name = "Some Very Long Device Name 2000";   // 31 chars: two GetDeviceName calls

        var info = await HidppDeviceInfo.ReadAsync(new HidppSession(new FakeDevice(name, 0), 1));

        Assert.Equal(new HidppDeviceInfo(name, DeviceKind.Keyboard), info);
    }

    [Fact]
    public async Task ReadAsync_UnknownWhenFeatureMissingOrSilent()
    {
        var noFeature = await HidppDeviceInfo.ReadAsync(new HidppSession(new FakeDevice("x", 3, hasNameFeature: false), 1));
        var silent = await HidppDeviceInfo.ReadAsync(
            new HidppSession(new FakeSilent(), 1));

        Assert.Equal(new HidppDeviceInfo(null, DeviceKind.Unknown), noFeature);
        Assert.Equal(new HidppDeviceInfo(null, DeviceKind.Unknown), silent);
    }

    private sealed class FakeSilent : IHidppTransport
    {
        public Task SendAsync(byte[] f, CancellationToken ct) => Task.CompletedTask;
        public Task<byte[]?> ReceiveAsync(TimeSpan t, CancellationToken ct) => Task.FromResult<byte[]?>(null);
    }
}
