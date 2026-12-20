using HidSharp;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Windows;

/// <summary>HID++ long-report transport over a HidSharp stream.</summary>
internal sealed class HidppHidTransport : IHidppTransport, IDisposable
{
    private readonly HidStream _stream;
    private readonly int _outputLength;
    private readonly int _inputLength;

    public HidppHidTransport(HidDevice device)
    {
        _outputLength = device.GetMaxOutputReportLength();
        _inputLength = device.GetMaxInputReportLength();
        _stream = device.Open();
        _stream.WriteTimeout = 1000;
    }

    public Task SendAsync(byte[] longReport, CancellationToken cancellationToken)
    {
        var buffer = new byte[Math.Max(_outputLength, longReport.Length)];
        longReport.CopyTo(buffer, 0);
        return Task.Run(() => _stream.Write(buffer), cancellationToken);
    }

    public Task<byte[]?> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        Task.Run<byte[]?>(() =>
        {
            _stream.ReadTimeout = Math.Max(1, (int)timeout.TotalMilliseconds);
            try
            {
                var buffer = new byte[Math.Max(_inputLength, HidppRoot.LongReportLength)];
                int read = _stream.Read(buffer);
                return buffer[..read];
            }
            catch (TimeoutException)
            {
                return null;
            }
        }, cancellationToken);

    public void Dispose() => _stream.Dispose();
}
