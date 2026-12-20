using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Core.Tests;

public class HidppRootTests
{
    [Fact]
    public void BuildGetFeature_LaysOutLongReport()
    {
        var f = HidppRoot.BuildGetFeature(deviceIndex: 1, featureId: 0x1004, softwareId: 0x07);

        Assert.Equal(20, f.Length);
        Assert.Equal(new byte[] { 0x11, 0x01, 0x00, 0x07, 0x10, 0x04 }, f[..6]);
        Assert.All(f[6..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void Parse_SupportedFeature()
    {
        var reply = new byte[20] { 0x11, 0x01, 0x00, 0x07, 0x09, 0x00, 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        var r = HidppRoot.ParseGetFeatureReply(reply, 1, 0x1004, 0x07);

        Assert.Equal(new GetFeatureReply(GetFeatureOutcome.Supported, 9, 0, 3), r);
    }

    [Fact]
    public void Parse_IndexZeroMeansNotSupported()
    {
        var reply = new byte[20] { 0x11, 0x01, 0x00, 0x07, 0x00, 0x00, 0x00, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        Assert.Equal(GetFeatureOutcome.NotSupported,
            HidppRoot.ParseGetFeatureReply(reply, 1, 0x1001, 0x07)!.Outcome);
    }

    [Fact]
    public void Parse_RootAtIndexZeroIsSupported()
    {
        var reply = new byte[20] { 0x11, 0x01, 0x00, 0x07, 0x00, 0x00, 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        Assert.Equal(GetFeatureOutcome.Supported,
            HidppRoot.ParseGetFeatureReply(reply, 1, 0x0000, 0x07)!.Outcome);
    }

    [Theory]
    [InlineData(0x8F)] // HID++ 1.0 error (receiver)
    [InlineData(0xFF)] // HID++ 2.0 error
    public void Parse_ErrorFrames(byte marker)
    {
        var reply = new byte[20] { 0x11, 0x01, marker, 0x00, 0x07, 0x09, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        Assert.Equal(new GetFeatureReply(GetFeatureOutcome.Error, ErrorCode: 0x09),
            HidppRoot.ParseGetFeatureReply(reply, 1, 0x1004, 0x07));
    }

    [Fact]
    public void Parse_IgnoresUnrelatedFrames()
    {
        var otherDevice = new byte[20] { 0x11, 0x02, 0x00, 0x07, 0x09, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        var otherSw = new byte[20] { 0x11, 0x01, 0x00, 0x05, 0x09, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        var notification = new byte[20] { 0x11, 0x01, 0x09, 0x10, 0x50, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        Assert.Null(HidppRoot.ParseGetFeatureReply(otherDevice, 1, 0x1004, 0x07));
        Assert.Null(HidppRoot.ParseGetFeatureReply(otherSw, 1, 0x1004, 0x07));
        Assert.Null(HidppRoot.ParseGetFeatureReply(notification, 1, 0x1004, 0x07));
        Assert.Null(HidppRoot.ParseGetFeatureReply(new byte[3], 1, 0x1004, 0x07));
    }
}
