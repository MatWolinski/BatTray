using Peritray.Core;
using Peritray.Core.Drivers;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Windows;

/// <summary>Owns the polling loop, the settings and the taskbar widget; there is no tray icon.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const int MaxFailuresBeforeUnavailable = 3;

    private readonly SettingsStore _store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Peritray", "settings.json"));
    private readonly PeritraySettings _settings;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly TaskbarWidget _widget;
    private SettingsPanel? _panel;
    private IPeripheralDriver? _driver;
    private IDisposable? _connection;
    private string? _name;
    private DeviceKind _kind;
    private DeviceStatus? _lastStatus;
    private int _failures;
    private bool _refreshing;
    private bool _deviceDisabled;   // the current device is switched off in settings: do not read or show it

    public TrayContext()
    {
        _settings = _store.Load();

        _widget = new TaskbarWidget();
        _widget.SettingsRequested += TogglePanel;
        _widget.SetLowBatteryPercent(_settings.LowBatteryPercent);
        Show(null);

        _timer = new System.Windows.Forms.Timer { Interval = _settings.PollSeconds * 1000 };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        _ = RefreshAsync();
    }

    private void TogglePanel()
    {
        if (_panel is { IsDisposed: false })
        {
            _panel.Close();
            return;
        }

        _panel = new SettingsPanel(_settings, LiveText, ApplySettings,
            refresh: () => _ = RefreshAsync(), exit: ExitThread);
        _panel.FormClosed += (_, _) => _panel = null;
        _panel.ShowNear(_widget.Bounds);
    }

    private string? LiveText(string deviceName) =>
        deviceName == _name && _lastStatus?.Percent is int percent ? $"{percent}%" : null;

    /// <summary>Called after every edit in the panel: persist, then apply what takes effect immediately.</summary>
    private void ApplySettings()
    {
        _store.Save(_settings);
        _timer.Interval = _settings.PollSeconds * 1000;
        _widget.SetLowBatteryPercent(_settings.LowBatteryPercent);

        bool disabled = _name is not null && _settings.Devices.TryGetValue(_name, out bool on) && !on;
        if (disabled && !_deviceDisabled)
        {
            _deviceDisabled = true;
            DropConnection();
            _widget.ShowPlaceholder(Strings.Get("TooltipAllDisabled"));
        }
        else if (!disabled && _deviceDisabled)
        {
            _deviceDisabled = false;
            _ = RefreshAsync();   // its result replaces the dinosaur
        }
    }

    private async Task RefreshAsync()
    {
        if (_refreshing || _deviceDisabled) return;
        _refreshing = true;
        try
        {
            var status = await TryReadAsync();
            if (status is null)
            {
                // Lost the device (asleep, unplugged, switched wired/wireless): look for it again right away.
                DropConnection();
                status = await TryDiscoverAsync();
            }
            if (_deviceDisabled) return;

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

            if (status is null && _name is null)
            {
                _widget.ShowPlaceholder(Strings.Get("TooltipNoDevice"));   // never seen a device: nothing to name
                return;
            }
            Show(status);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void DropConnection()
    {
        _connection?.Dispose();
        (_driver, _connection) = (null, null);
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
            (_name, _kind) = (found.Name, found.Kind);

            if (_settings.Devices.TryAdd(found.Name, true)) _store.Save(_settings);
            if (!_settings.Devices[found.Name])
            {
                // Seen before and switched off: do not keep it open or show it.
                found.Connection.Dispose();
                _deviceDisabled = true;
                _widget.ShowPlaceholder(Strings.Get("TooltipAllDisabled"));
                return null;
            }

            (_driver, _connection) = (found.Driver, found.Connection);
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
            _panel?.Dispose();
            _widget.Dispose();
            _connection?.Dispose();
        }
        base.Dispose(disposing);
    }
}
