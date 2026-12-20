<p align="center">
  <img src="assets/logo-128.png" alt="Peritray logo" width="96">
</p>

# Peritray

A lightweight Windows taskbar widget that shows the battery level of your wireless peripherals
(mouse, keyboard, headphones), with a small settings flyout. It is meant as a light alternative to
heavy vendor software such as Logitech G HUB, in the same spirit as G-Helper for ASUS laptops.

The widget sits on the taskbar, just left of the notification area: a device icon and the battery
percentage. It turns green while charging and red when the battery is low. Right-click it to open the
settings panel.

## Status

Early and experimental. Each supported device is verified on a single unit.

| Device | Connection | Status |
|---|---|---|
| Logitech G502 X PLUS | Lightspeed receiver or USB cable (HID++ 2.0, UnifiedBattery) | Works. Battery level and charging state read on real hardware |
| Aula F75 Max keyboard | Bluetooth LE | Works: shown in the widget from the battery value Windows keeps for it. Not compared with the keyboard's own indicator; charging state is not available. No battery over its 2.4 GHz dongle |
| Sennheiser Momentum 4 (Creative BT-W6 dongle) | USB dongle | Enumerated only; no battery source found yet |

Probe results and protocol notes are in [`docs/devices.md`](docs/devices.md). A device is only listed as
working after it has been checked on real hardware.

## Settings

Right-click the widget. The panel lets you switch devices on or off, set the low-battery threshold,
set the refresh interval and start Peritray with Windows. Settings are stored in
`%APPDATA%\Peritray\settings.json`. When no device is shown, the widget turns into a small dinosaur so
the panel is always reachable.

## Building

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```
dotnet build
dotnet test
dotnet run --project src/Peritray.Windows   # Windows only
```

The core library and tests also build and run on Linux/WSL, but the app itself only runs on Windows and
needs access to the devices' HID interfaces.

Windows' Smart App Control blocks unsigned, locally built binaries. To run a build from source you
need to turn it off or sign the binaries.

## Safety

Peritray only reads from devices. It sends read-only HID++ queries and never writes settings, firmware
or flash. Any future write (DPI, lighting, profiles) will be an explicit action in the UI, never a
background side effect.

## Repository layout

- `src/Peritray.Core` - device drivers, battery logic and settings. No UI, no Windows-only types.
- `src/Peritray.Windows` - the taskbar widget and settings panel (WinForms).
- `src/Peritray.Core.Tests` - unit tests, including protocol frame parsers.
- `tools/` - hardware probes (`probe_hidpp.py`, `Peritray.Probe`) and `make_logo.py`.
- `docs/` - device probe results and protocol notes.

## License

[MIT](LICENSE). The logo in `assets/` is generated from the dinosaur in the app and is covered by the
same license.
