# Device probe results

Probe tools: `tools/probe_hidpp.py` (Windows, pure Python) and `tools/Peritray.Probe` (.NET; blocked by
Windows App Control on the dev machine, so the Python one was used). Default mode is read-only
enumeration; `--hidpp` sends only `IRoot.GetFeature`. Serial numbers and device paths are not recorded.

Probe date: 2026-12-20. Host: Windows 11, G HUB closed.

## Logitech G502 X PLUS (Lightspeed) via USB Receiver, 046D:C547

Status: **works end to end.** Probe reads 53% (discharging and charging states observed). The tray app
(`Peritray.Windows`) running `HidppBatteryDriver` on Windows showed "Logitech: 53% (ładowanie)" with the cable
plugged in (2026-12-20). Not yet compared against the vendor software, not yet tested over the receiver
in the tray app, and statuses 2-7 are still unverified.

HID++ interface: usage `FF00:0002`, 20-byte long reports (report ID `0x11`). The short interface
`FF00:0001` (7 bytes) also exists and was not used.

Only receiver slot (device index) `0x01` answered; slots 2-6 and `0xFF` gave no answer within 800 ms.
Slot 1 confirmed by name via DeviceNameType: `G502 X PLUS`.

| Feature | ID | Result | Feature index | Version |
|---|---|---|---|---|
| FeatureSet | 0x0001 | supported | 0x01 | 2 |
| DeviceFwVersion | 0x0003 | supported | 0x02 | 4 |
| DeviceNameType | 0x0005 | supported | 0x03 | 0 |
| BatteryLevelStatus | 0x1000 | not supported | - | - |
| BatteryVoltage | 0x1001 | not supported | - | - |
| UnifiedBattery | 0x1004 | supported | 0x06 | 3 |

Conclusion: battery is read through **UnifiedBattery (0x1004)**, not 0x1000 or 0x1001. Feature indexes
are per device and firmware, so a driver must resolve them through IRoot at runtime, never hard-code them.

### UnifiedBattery (0x1004, feature index 0x06) captured payloads

First 8 payload bytes (after the 4-byte header), mouse awake, on battery:

| Call | Payload | Reading |
|---|---|---|
| GetCapabilities (fn 0) | `0f 0f 01 00 00 00 00 00` | not parsed; meaning of bytes unverified |
| GetStatus (fn 1), on battery | `35 04 00 00 00 00 00 00` | 0x35 = 53 %, level bucket 0x04, charging status 0 (discharging), external power 0 |
| GetStatus (fn 1), cable plugged in | `35 04 01 01 00 00 00 00` | same 53 %, charging status 1 (recharging), external power 1 |

Verified: percentage byte (53 %, consistent with level bucket "good"), status 0 = discharging,
status 1 + external power 1 = charging with the cable plugged in.
**Unverified:** status values 2-7 (almost full, full, slow charge, errors; need a capture near 100 % or a fault)
and that 53 % matches the vendor software at the same moment.

### Wired mode

With the charging cable plugged in, the mouse also enumerates as its own HID device `046D:C095`
("G502 X PLUS") with a HID++ interface, and answered at device index `0x01` there (indexes `0x00` and `0xFF`
were not tried). The receiver (`C547`) did not answer for slot 1 at that moment, so a driver must not assume
the receiver is the only route to the mouse.

## Creative BT-W6 dongle (Sennheiser Momentum 4), 041E:3132

Status: **only enumerated; battery availability unknown.**

Interfaces seen (usage page:usage, in/out/feature report lengths):

| Usage | In/Out/Feat | Likely role |
|---|---|---|
| 000B:0005 | 3/2/0 | telephony (headset buttons) |
| 000C:0001 | 3/0/0 | consumer control (volume, media) |
| FF00:0001 | 17/255/63 | vendor-defined |
| FF00:0003 | 447/447/0 | vendor-defined |
| FF00:0003 | 0/0/256 | vendor-defined (feature only) |
| FF01:0001 | 65/65/0 | vendor-defined |

No standard HID battery usage (usage page 0x06) is exposed. A battery value, if the dongle reports one,
would be in a vendor interface, which needs a passive capture before any request is sent.

## Aula keyboard

Status: **not probed.** The keyboard was not connected during the probe, so its absence from the
enumeration says nothing about support. Re-run `probe_hidpp.py` with it connected (and note whether it is
wired, 2.4 GHz dongle or Bluetooth). Model still needed.

## Other HID devices on the host (not targets)

- 046D:C232: Logitech keyboard-usage device, product name unreadable. Not identified.
- 0B05:19B6: ASUS N-KEY (laptop keyboard).
- 2808:0106: I2C HID (touchpad/touch).
