using Peritray.Core;
using Peritray.Core.Drivers;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Windows;

/// <summary>Owns the polling loop and the taskbar widget; there is no tray icon.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);
    private const int MaxFailuresBeforeUnavailable = 3;

    private readonly System.Windows.Forms.Timer _timer;
    private readonly TaskbarWidget _widget;
    private IPeripheralDriver? _driver;
    private IDisposable? _connection;
    private string? _name;
    private DeviceKind _kind;
    private DeviceStatus? _lastStatus;
    private int _failures;
    private bool _refreshing;

    public TrayContext()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(Strings.Get("MenuRefresh"), null, async (_, _) => await RefreshAsync());
        menu.Items.Add(Strings.Get("MenuExit"), null, (_, _) => ExitThread());

        _widget = new TaskbarWidget(menu);
        Show(null);

        _timer = new System.Windows.Forms.Timer { Interval = (int)PollInterval.TotalMilliseconds };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var status = await TryReadAsync();
            if (status is null)
            {
                // Lost the device (asleep, unplugged, switched wired/wireless): look for it again right away.
                _connection?.Dispose();
                (_driver, _connection) = (null, null);
                status = await TryDiscoverAsync();
            }

            if (status is not null)
            {
                (_lastStatus, _failures) = (status, 0);
            }
            else if (++_failures < MaxFailuresBeforeUnavailable && _lastStatus is not null)
            {
                status = _lastStatus;   // brief dropout: keep showing the last value instead of flashing "?"
            }
            else
            {
                _lastStatus = null;
            }
            Show(status);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private async Task<DeviceStatus?> TryReadAsync()
    {
        if (_driver is null) return null;
        try { return await _driver.ReadStatusAsync(); }
        catch (Exception) { return null; }
    }

    private async Task<DeviceStatus?> TryDiscoverAsync()
    {
        try
        {
            if (await LogitechDiscovery.FindAsync() is not { } found) return null;
            (_driver, _connection) = (found.Driver, found.Connection);
            (_name, _kind) = (found.Name, found.Kind);
            return found.Status;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void Show(DeviceStatus? status)
    {
        bool available = status?.Percent is not null;
        bool charging = status?.IsCharging ?? false;

        string name = _name ?? Strings.Get("DeviceUnknownName");
        string tooltip = !available
            ? string.Format(Strings.Get("TooltipUnavailable"), name)
            : string.Format(Strings.Get(charging ? "TooltipCharging" : "TooltipBattery"), name, status!.Percent);

        _widget.SetStatus(status?.Percent, charging, available, tooltip, _kind);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _widget.Dispose();
            _connection?.Dispose();
        }
        base.Dispose(disposing);
    }
}
