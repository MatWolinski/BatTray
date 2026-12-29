<p align="center">
  <img src="assets/logo-128.png" alt="BatTray logo" width="96">
</p>

# BatTray

A lightweight Windows taskbar widget that shows the battery level of your wireless peripherals
(mouse, keyboard, headphones), with a small settings flyout. It is meant as a light alternative to
heavy vendor software such as Logitech G HUB, in the same spirit as G-Helper for ASUS laptops.

The widget sits on the taskbar, just left of the notification area: a device icon and the battery
percentage. It turns green while charging and red when the battery is low. Right-click it to open the
settings panel.

<p align="center">
  <img src="assets/screenshot.png" alt="BatTray settings panel above the taskbar widget" width="366">
</p>

## Status

Early and experimental. Each supported device is verified on a single unit.

| Device | Connection | Status |
|---|---|---|
| Logitech G502 X PLUS | Lightspeed receiver or USB cable (HID++ 2.0, UnifiedBattery) | Works. Battery level and charging state read on real hardware |
| Aula F75 Max keyboard | Bluetooth LE | Works: shown in the widget from the battery value Windows keeps for it. Not compared with the keyboard's own indicator; charging state is not available. No battery over its 2.4 GHz dongle |
| Sennheiser Momentum 4 headphones | Bluetooth, paired directly with Windows | Works: shown in the widget from the battery value Windows keeps for it. Not compared with vendor software; charging state is not available |
| Sennheiser Momentum 4 headphones | Creative BT-W6 USB dongle | Not supported: no battery value found over the dongle |

Probe results and protocol notes are in [`docs/devices.md`](docs/devices.md). A device is only listed as
working after it has been checked on real hardware.

## Install

Download `BatTray-<version>-setup.exe` from the
[latest release](https://github.com/MatWolinski/BatTray/releases/latest) and run it. It installs for the current
user only (no administrator rights) into `%LOCALAPPDATA%\Programs\BatTray`. No .NET installation is needed.

Without installing: download `BatTray-<version>-win-x64.zip`, unzip it into a folder where it can stay and run
`BatTray.Windows.exe`.

On first run BatTray adds itself to the Start menu, so you can find it by searching for "BatTray". Starting it
while it is already running opens the settings panel.

The binary is not signed. Windows SmartScreen may warn about it, and Smart App Control, if turned on, blocks it.

To avoid the SmartScreen warning, unblock the download **before** running or unzipping it: right-click it, choose
**Properties**, tick **Unblock** and press **OK**. Do this only for a file downloaded from the release page above.
This does not help with Smart App Control.

## Settings

Right-click the widget to open the panel. There you can:

- switch devices on or off,
- rename a device with the pencil next to it: save or drop the change, or restore the original name,
- reorder devices with the arrows shown after pressing the pencil; the widget follows the same order,
- pick a device's icon after pressing the pencil (mouse, keyboard, headset, gamepad, speaker, none, or automatic;
  a device that is not recognised gets a question mark),
- set the low-battery threshold and the refresh interval,
- start BatTray with Windows,
- add a tray icon (optional; the way into the settings when the taskbar is vertical and the widget is hidden),
- change the language (Polish or English).

Settings are stored in `%APPDATA%\BatTray\settings.json`.

## Behavior

- When a device drops to the low-battery threshold, Windows shows one notification. It repeats only after the
  device has been charged.
- A device that stops answering (asleep or switched off) stays in grey with its last reading for up to 12 hours.
  The tooltip says when that was.
- Devices are read at the set interval, a few seconds after a device is plugged in or removed, and about 3, 10 and 30
  seconds after the computer wakes up or is unlocked.
- When no device is shown, the widget turns into a small dinosaur, so the panel is always reachable.
- If "start with Windows" points to a missing file or an older version, running BatTray (for example after
  moving its folder or unzipping a newer one) fixes the path and tells you. The Start menu entry follows the same
  rule.

## Uninstall

If you used the installer, remove BatTray in Windows **Settings > Apps > Installed apps**. Your settings in
`%APPDATA%\BatTray` are kept; delete that folder if you do not want them.

If you unzipped it, remove it by hand:

1. Open the panel, untick **Start with Windows** and press **Exit**.
2. Delete the program's folder.
3. Delete `BatTray.lnk` from `%APPDATA%\Microsoft\Windows\Start Menu\Programs`.
4. To remove the settings too, delete `%APPDATA%\BatTray`.

## Building

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```
dotnet build
dotnet test
dotnet run --project src/BatTray.Windows   # Windows only
```

The core library and tests also build and run on Linux/WSL, but the app itself only runs on Windows and
needs access to the devices' HID interfaces.

Windows' Smart App Control blocks unsigned, locally built binaries. To run a build from source you
need to turn it off or sign the binaries.

## Safety

BatTray only reads from devices. It sends read-only HID++ queries and never writes settings, firmware
or flash. Any future write (DPI, lighting, profiles) will be an explicit action in the UI, never a
background side effect.

Once a day, and when you press **Refresh**, BatTray asks GitHub whether a newer release exists and, if so, shows an update link in the settings
panel. Nothing about you or your devices is sent, and nothing is installed by itself: only clicking the link
downloads the release, checks its SHA-256, replaces the program and restarts it. The checksum catches a damaged
download; since releases are unsigned, the update trusts whatever this GitHub repository publishes.

## Repository layout

- `src/BatTray.Core` - device drivers, battery logic and settings. No UI, no Windows-only types.
- `src/BatTray.Windows` - the taskbar widget and settings panel (WinForms).
- `src/BatTray.Core.Tests` - unit tests, including protocol frame parsers.
- `tools/` - hardware probes (`probe_hidpp.py`, `BatTray.Probe`) and `make_logo.py`.
- `docs/` - device probe results and protocol notes.

## License

[MIT](LICENSE). The logo in `assets/` is a pixel-art bat generated by `tools/make_logo.py` and is covered by the
same license.
