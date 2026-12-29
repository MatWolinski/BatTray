using Microsoft.Win32;
using BatTray.Core;
using BatTray.Core.Drivers;

namespace BatTray.Windows;

/// <summary>
/// Owns the polling loop, the settings and the single taskbar widget. Devices come from two sources:
/// a Logitech HID++ device (read over HID) and Bluetooth devices whose battery Windows already knows.
/// Each enabled device becomes one item on the widget.
/// </summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly SettingsStore _store = new(SettingsStore.DefaultPath);
    private readonly BatTraySettings _settings;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly TaskbarWidget _widget;
    // Device and wake events come in bursts, and devices need a moment to answer: read a little later. After a wake
    // or unlock a mouse may answer only once it is moved, so read a few times: about 3, 10 and 30 seconds after.
    private static readonly int[] WakeDelays = { 3000, 7000, 20000 };
    private int _wakeStep = WakeDelays.Length - 1;   // past the last step: a single read
    private readonly System.Windows.Forms.Timer _soon = new();
    private SettingsPanel? _panel;
    private readonly TrayIcon _trayIcon = new();
    private Rectangle? _panelAnchor;       // where the tray icon was clicked; null = next to the widget
    private long _panelClosedAt;
    private readonly LowBatteryAlert _lowBattery = new();

    private readonly List<DeviceState> _devices = new();                       // seen this session, first seen first
    // A device is shown while it has a reading (Last), including when asleep. The on/off choice per name lives in
    // settings, so a device that comes back keeps it.
    private readonly Dictionary<string, DeviceKind> _kinds = new();            // icon kind per device name
    private LogitechConnection? _logitech;
    private string? _logitechDisabledName;   // the HID++ device is switched off in settings: do not open or poll it
    private Task _refresh = Task.CompletedTask;

    private DateTime _updateCheckedAt;
    private string? _newerVersion;
    private bool _updating;

    private sealed record LogitechConnection(IPeripheralDriver Driver, IDisposable Connection, string Name, DeviceKind Kind);

    private readonly RegisteredWaitHandle _showSettingsWait;

    public TrayContext(WaitHandle showSettings)
    {
        _settings = _store.Load();
        Strings.Use(_settings.Language);

        _widget = new TaskbarWidget();
        _widget.SettingsRequested += () => TogglePanel(null);
        // Clicking the icon takes focus from the open panel, which closes it first: do not reopen it at once.
        _trayIcon.Clicked += () =>
        {
            if (Environment.TickCount64 - _panelClosedAt > 300) TogglePanel(new Rectangle(Cursor.Position, new Size(1, 1)));
        };
        _trayIcon.Visible = _settings.ShowTrayIcon;
        _widget.SetLowBatteryPercent(_settings.LowBatteryPercent);   // the widget appears after the first read

        _timer = new System.Windows.Forms.Timer { Interval = _settings.PollSeconds * 1000 };
        _timer.Tick += async (_, _) =>
        {
            _ = CheckForUpdateAsync();
            await RefreshAsync();
        };
        _timer.Start();
        _soon.Tick += async (_, _) =>
        {
            _soon.Stop();
            if (_wakeStep < WakeDelays.Length - 1)
            {
                _soon.Interval = WakeDelays[++_wakeStep];
                _soon.Start();   // before the read, so an event arriving during it can start over
            }
            await RefreshAsync();
        };
        _widget.DevicesChanged += RefreshSoon;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        _ = CheckForUpdateAsync();
        _ = RefreshAsync();
        SelfUpdate.CleanUp(Environment.ProcessPath!);
        StartMenuShortcut.Ensure();
        InstalledCopy.UpdateVersion();
        var ui = SynchronizationContext.Current!;   // installed when the widget was created
        _showSettingsWait = ThreadPool.RegisterWaitForSingleObject(showSettings, (_, _) => ui.Post(_ =>
        {
            if (_panel is not { IsDisposed: false }) TogglePanel(null);
        }, null), null, Timeout.Infinite, executeOnlyOnce: false);
        if (Autostart.Repair() is { } changed) Autostart.ShowRepaired(changed);
    }

    private void RefreshSoon()
    {
        _soon.Stop();
        _soon.Interval = WakeDelays[0];
        _soon.Start();
    }

    private void RefreshAfterWake()
    {
        _wakeStep = 0;
        RefreshSoon();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) RefreshAfterWake();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock) RefreshAfterWake();
    }

    private async Task UpdateAsync()
    {
        if (_updating || _newerVersion is not { } version) return;
        _updating = true;
        if (await LatestRelease.InstallAsync(version))
        {
            ExitThread();
            return;
        }
        _updating = false;
        _panel?.Close();
        LatestRelease.OpenPage();   // the manual way still works
    }

    /// <summary>At most once a day unless the user asked. A failed check keeps what an earlier one found.</summary>
    private async Task CheckForUpdateAsync(bool asked = false)
    {
        if (!asked && DateTime.UtcNow - _updateCheckedAt < TimeSpan.FromDays(1)) return;
        _updateCheckedAt = DateTime.UtcNow;
        _newerVersion = await LatestRelease.FindNewerAsync() ?? _newerVersion;
    }

    private void TogglePanel(Rectangle? anchor)
    {
        if (_panel is { IsDisposed: false })
        {
            _panel.Close();
            return;
        }

        _panelAnchor = anchor;
        OpenPanel();
    }

    private void OpenPanel()
    {
        _panel = new SettingsPanel(_settings, PresentDeviceNames(), LiveText, KindOf, ApplySettings,
            refresh: () => _ = RefreshFromPanelAsync(), exit: ExitThread,
            _newerVersion, _updating, update: () => _ = UpdateAsync());
        _panel.FormClosed += (_, _) => (_panel, _panelClosedAt) = (null, Environment.TickCount64);
        _panel.ShowNear(_panelAnchor ?? _widget.ScreenBounds);
    }

    /// <summary>Devices found right now (or switched off by the user while present), in first-seen order.</summary>
    private List<string> PresentDeviceNames() => _devices.Where(d => d.Last is not null).Select(d => d.Name).ToList();

    private (string Text, bool Asleep)? LiveText(string deviceName) =>
        _devices.FirstOrDefault(d => d.Name == deviceName) is { Last.Percent: int percent } device
            ? ($"{percent}%", device.IsAsleep)
            : null;

    private DeviceKind KindOf(string deviceName) =>
        _devices.FirstOrDefault(d => d.Name == deviceName)?.Kind ?? DeviceKind.Unknown;

    private bool IsEnabled(string name) => !_settings.Devices.TryGetValue(name, out bool on) || on;

    /// <summary>Called after every edit in the panel: persist, then apply what takes effect immediately.</summary>
    private void ApplySettings()
    {
        _store.Save(_settings);
        _timer.Interval = _settings.PollSeconds * 1000;
        _widget.SetLowBatteryPercent(_settings.LowBatteryPercent);
        _trayIcon.Visible = _settings.ShowTrayIcon;

        if (Strings.Use(_settings.Language) && _panel is { IsDisposed: false } open)
        {
            // The panel's texts were built in the old language: rebuild it in the new one.
            _widget.BeginInvoke(() =>
            {
                open.Close();
                OpenPanel();
            });
        }

        if (_logitech is { } current && !IsEnabled(current.Name))
        {
            current.Connection.Dispose();   // switched off: stop holding the HID interface open
            (_logitech, _logitechDisabledName) = (null, current.Name);
        }

        Render();   // toggling a device adds or removes its item straight away

        if (_logitechDisabledName is { } name && IsEnabled(name))
        {
            _logitechDisabledName = null;
            _ = RefreshAsync();   // switched back on: read it now
        }
    }

    /// <summary>Reads all devices. While a read is running, callers get that same read to wait for.</summary>
    private Task RefreshAsync() => _refresh.IsCompleted ? _refresh = ReadDevicesAsync() : _refresh;

    /// <summary>The panel's button: keep the panel open, then rebuild it with the new readings
    /// and any newer version.</summary>
    private async Task RefreshFromPanelAsync()
    {
        var panel = _panel;
        // A read often takes a few milliseconds; the delay keeps the indicator visible.
        await Task.WhenAll(RefreshAsync(), CheckForUpdateAsync(asked: true), Task.Delay(600));
        if (panel is null || panel != _panel || panel.IsDisposed) return;   // closed in the meantime
        panel.Close();
        OpenPanel();
    }

    private async Task ReadDevicesAsync()
    {
        var readings = new Dictionary<string, (DeviceKind Kind, DeviceStatus? Status)>();
        await ReadLogitechAsync(readings);
        await ReadBluetoothAsync(readings);

        foreach (var (name, reading) in readings)
        {
            var state = _devices.FirstOrDefault(d => d.Name == name);
            if (state is null)
            {
                state = new DeviceState(name, reading.Kind);
                _devices.Add(state);
                if (_settings.Devices.TryAdd(name, true)) _store.Save(_settings);
            }
            if (state.Kind == DeviceKind.Unknown) state.Kind = reading.Kind;   // the icon can be learned later
            state.Record(reading.Status, DateTime.UtcNow);
        }

        // A device seen earlier that gave no reading this time counts as a miss. The HID++ device the user
        // switched off is not polled at all, so its silence says nothing: keep its last state.
        foreach (var missing in _devices.Where(d => !readings.ContainsKey(d.Name) && d.Name != _logitechDisabledName))
            missing.Record(null, DateTime.UtcNow);

        Render();
        NotifyLowBattery(readings);
    }

    private void NotifyLowBattery(Dictionary<string, (DeviceKind Kind, DeviceStatus? Status)> readings)
    {
        var lines = new List<string>();
        foreach (var (name, reading) in readings)
        {
            if (reading.Status is { } status && IsEnabled(name)
                && _lowBattery.ShouldNotify(name, status, _settings.LowBatteryPercent))
                lines.Add(string.Format(Strings.Get("NotifyLowBattery"), _settings.DisplayName(name), status.Percent));
        }
        if (lines.Count > 0) _trayIcon.Notify(string.Join("\n", lines));
    }

    private async Task ReadLogitechAsync(Dictionary<string, (DeviceKind, DeviceStatus?)> readings)
    {
        if (_logitechDisabledName is { } disabled)
        {
            if (!IsEnabled(disabled)) return;
            _logitechDisabledName = null;
        }

        DeviceStatus? status = null;
        if (_logitech is not null)
        {
            try { status = await _logitech.Driver.ReadStatusAsync(); }
            catch (Exception) { status = null; }

            if (status is null)
            {
                // Lost the device (asleep, unplugged, switched wired/wireless): look for it again right away.
                _logitech.Connection.Dispose();
                _logitech = null;
            }
        }

        if (_logitech is null)
        {
            try
            {
                if (await LogitechDiscovery.FindAsync() is { } found)
                {
                    if (_settings.Devices.TryAdd(found.Name, true)) _store.Save(_settings);
                    if (!IsEnabled(found.Name))
                    {
                        found.Connection.Dispose();   // seen before and switched off: do not keep it open
                        _logitechDisabledName = found.Name;
                        readings[found.Name] = (found.Kind, found.Status);   // present, so the panel can list it
                        return;
                    }
                    _logitech = new LogitechConnection(found.Driver, found.Connection, found.Name, found.Kind);
                    status = found.Status;
                }
            }
            catch (Exception)
            {
                return;
            }
        }

        if (_logitech is not null) readings[_logitech.Name] = (_logitech.Kind, status);
    }

    private async Task ReadBluetoothAsync(Dictionary<string, (DeviceKind, DeviceStatus?)> readings)
    {
        IReadOnlyList<BluetoothBatteryReading> found;
        try { found = await Task.Run(BluetoothBattery.ReadAll); }
        catch (Exception) { return; }

        foreach (var device in found)
        {
            if (readings.ContainsKey(device.Name)) continue;   // already provided by the HID++ source

            if (!_kinds.TryGetValue(device.Name, out var kind))
            {
                kind = await Task.Run(() => DeviceKindLookup.For(device.Name, device.Address));
                // Right after startup a BLE keyboard may not expose its HID interfaces yet: do not cache
                // "unknown", ask again on the next poll.
                if (kind != DeviceKind.Unknown) _kinds[device.Name] = kind;
            }

            // Windows does not report charging for these devices.
            readings[device.Name] = (kind, new DeviceStatus(device.Percent, IsCharging: false));
        }
    }

    private void Render()
    {
        var present = _devices.Where(d => d.Last is not null).ToList();
        var items = _settings.Sorted(present.Select(d => d.Name))
            .Where(IsEnabled)
            .Select(name => present.First(d => d.Name == name))
            .Select(d => new WidgetItem(_settings.DisplayName(d.Name),
                DeviceIcons.Resolve(_settings.IconFor(d.Name), d.Kind), d.Last?.Percent,
                !d.IsAsleep && (d.Last?.IsCharging ?? false), d.IsAsleep, d.SeenAt))
            .ToList();

        if (items.Count == 0)
        {
            // Everything found is off, or nothing was found: show the stand-in so the settings stay reachable.
            bool allOff = present.Count > 0;
            string hint = Strings.Get(allOff ? "TooltipAllDisabled" : "TooltipNoDevice");
            _widget.ShowPlaceholder(hint);
            _trayIcon.Tooltip = hint;
            return;
        }

        string tooltip = string.Join("\n", items.Select(i =>
            i.Asleep ? string.Format(Strings.Get("TooltipAsleep"), i.Name, i.Percent, i.SeenAt.ToLocalTime().ToString("t"))
            : i.Percent is not int percent ? string.Format(Strings.Get("TooltipUnavailable"), i.Name)
            : string.Format(Strings.Get(i.Charging ? "TooltipCharging" : "TooltipBattery"), i.Name, percent)));
        _widget.SetItems(items, tooltip);
        _trayIcon.Tooltip = tooltip;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _showSettingsWait.Unregister(null);
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;   // static events
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _soon.Dispose();
            _timer.Dispose();
            _panel?.Dispose();
            _widget.Dispose();
            _trayIcon.Dispose();
            _logitech?.Connection.Dispose();
        }
        base.Dispose(disposing);
    }
}
