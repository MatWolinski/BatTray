# Device probe results

Probe tools: `tools/probe_hidpp.py` (Windows, pure Python) and `tools/BatTray.Probe` (.NET; blocked by
Windows App Control on the dev machine, so the Python one was used). Default mode is read-only
enumeration; `--hidpp` sends only `IRoot.GetFeature`. Serial numbers and device paths are not recorded.

Probe date: 2026-12-20. Host: Windows 11, G HUB closed.

## Logitech G502 X PLUS (Lightspeed) via USB Receiver, 046D:C547

Status: **works end to end.** Probe reads 53% (discharging and charging states observed). The tray app
(`BatTray.Windows`) running `HidppBatteryDriver` on Windows showed "Logitech: 53% (ładowanie)" with the cable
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

## Sennheiser Momentum 4 paired directly over Bluetooth

Status: **works.** The app reads the value Windows keeps for the paired headset; on real hardware it showed more
than 80 % (2026-12-20). Charging state is not available.

Paired straight to Windows (not through the Creative dongle), the headset has several Bluetooth device
nodes: the device itself ("MOMENTUM 4"), two "Avrcp Transport" nodes, a Hands-Free node (class MEDIA) and
"MOMENTUM 4 Hands-Free AG" (class **System**). The battery property `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`
is **only on the Hands-Free AG node** (value 100 when probed); the other nodes, including the one named
"MOMENTUM 4", have none. A reader that only looks at class Bluetooth therefore misses it, so the app reads
every node under the BTHENUM and BTHLE enumerators and joins them by Bluetooth address, taking the name from the
device node. Not yet verified: that the value matches the headset's real charge (not compared with the vendor
software), and how it behaves when the
headset is off or when no call/Hands-Free connection is active.

## Creative BT-W6 dongle (Sennheiser Momentum 4), 041E:3132

Status: **not supported; no battery value found over the dongle.** Two passive captures (below and in
`docs/protocols/creative-bt-w6.md`) show only connection events and one unexplained state byte. With the headset
paired **directly to Windows over Bluetooth** its battery works (previous section). Whether the dongle can report a
battery at all is unknown: if it can, it would have to be asked, which means a reverse-engineering session.

Creative's own app (Creative app, Windows) was checked on 2026-12-22: its Device and Bluetooth Devices pages
(Bluetooth mode, GMAP, aptX preference, microphone input, LE Audio broadcast) and the Bluetooth Pairing page show
no headset battery. So there is no vendor application whose USB traffic could be captured to learn the request.
Decision: leave the dongle unsupported; the only remaining route is a deliberate reverse-engineering session
with unknown commands, which needs the user's explicit approval (AGENTS.md).

A second device, `3542:1000` "MOMENTUM 4", appeared in a later enumeration, with interfaces
`0001:0000` (33/33/0, undefined generic desktop usage), `000B:0005` (3/2/0, telephony) and `000C:0001`
(3/0/0, consumer control). It is not yet known how that device is connected (the headphones over USB cable,
or the dongle presenting itself under another ID). The 33-byte in/out interface is a candidate for state
including battery, protocol unknown.

Descriptor check (`--caps 3542:1000`, read-only): **no standard HID battery usage.** The device declares
headset buttons (telephony: hook switch/mute, report 2; consumer control: play/pause, next/previous, volume,
report 1) and one vendor-style interface with input and output report 16 (usage 0001:0000, 32 data bytes).
That last one is the only place a battery value could be, and it is a proprietary protocol.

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

## Aula F75 Max over Bluetooth LE (Windows battery property)

Status: **works in the widget.** The app reads the value Windows keeps for the paired keyboard and shows it
next to a keyboard icon (89% seen). Not compared with the keyboard's own indicator.

Keyboard model: AULA F75 Max (Windows shows it as "AULA F75Max-3"). Paired directly with Windows over
Bluetooth LE. Querying the Bluetooth devices' PnP property `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`
(with `Get-PnpDeviceProperty`, read-only) returned **90** for it. The key is not officially documented and
is known here from memory of community scripts; its presence for this keyboard is what was observed.

Charging: with a USB cable plugged in, the HID enumeration is unchanged (no new USB device appears; the
keyboard stays on Bluetooth), and Windows gives only a percentage, so the charging state is not available.

Not yet verified: that 90 matches the keyboard's own battery indicator, how often Windows refreshes the
value, what the property does while the keyboard is asleep or disconnected, and whether charging is
reported anywhere (assume unknown). A paired Logitech MX Master 2S showed no value for the same property.

Windows keeps that value after the keyboard disconnects (88 % seen with the keyboard away, 2026-12-27). The
property `{83DA6326-97A6-4088-9453-A1923F573B29} 15` on the device node was `False` then, so the app does not
take a reading from a device whose node says it is not connected (one seen earlier stays grey). Its value while connected has not been probed, and nothing was
probed for the headset.

Over Bluetooth the keyboard shows up as HID interfaces with an **empty product name** (so it cannot be matched
by name): keyboard (`0001:0006`, twice), mouse, system control and consumer control, no vendor interfaces.
`probe_hidpp.py --paths` shows that every interface path has the shape
`\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&0105ac_pid&024f_rev&0138_<12 hex address>&colNN#...`:
the HID-over-GATT service GUID plus the keyboard's Bluetooth address. The same 12 digits are in the Bluetooth
device's instance ID (`DEV_<12 hex>`), which is how the app links a Bluetooth battery reading to its HID
interfaces and so to an icon. The address is used only in memory and is never printed or stored.

The 2.4 GHz dongle, by contrast, exposes **no** battery (see the next section), so battery readout needs the
keyboard connected over Bluetooth.

## Aula keyboard via 2.4 GHz dongle, 05AC:024F ("2.4G Dongle")

Status: **enumerated only; battery source unknown.** Bluetooth pairing was not possible, so only the
2.4 GHz dongle was probed. The exact keyboard model is still needed.

The dongle reports Apple's vendor ID (05AC) with a generic keyboard product ID, which is common for cheap
keyboards that reuse an ID; it does not identify the maker. Interfaces (usage page:usage, in/out/feature):

| Usage | In/Out/Feat | Likely role |
|---|---|---|
| 0001:0006 | 9/2/0 | boot keyboard (with LED output) |
| 0001:0006 | 16/0/0 | second keyboard collection (N-key rollover) |
| 0001:0002 | 6/0/0 | mouse |
| 0001:000E | 9/0/0 | unidentified generic desktop usage |
| 0001:0080 | 2/0/0 | system control |
| 000C:0001 | 3/0/0 | consumer control (media keys) |
| FF60:0061 | 33/33/0 | vendor; this exact page/usage pair is what QMK/VIA firmware uses for "raw HID" (not confirmed here) |
| FF59:0061 | 65/65/0 | vendor, 64-byte reports, purpose unknown |
| FFFF:0001 | 4/0/0 | vendor, purpose unknown |

Descriptor check (`probe_hidpp.py --caps 05AC:024F`, read-only): **no standard HID battery usage anywhere**
(no Generic Device Controls 0x0006, no Battery System 0x0085). Declared usages: pointer (X, Y, wheel, 3 buttons),
keyboard (0007 keys, modifiers, LED output 0008), N-key rollover keys, a digitizer-like collection (0001:000E
with 000D:0048), system control, consumer control, and three vendor interfaces:
`FF59:0061` (in `FF59:0062`, out `FF59:0063`, 64-byte reports), `FF60:0061` (in `FF60:0062`, out `FF60:0063`,
32-byte) and `FFFF:0001` (input report 5, 3 data bytes, unknown purpose).

Conclusion per the project rule: there is no standard battery report over this dongle, so it is **not
supported** in 2.4 GHz mode. Anything vendor-specific would need a deliberate, documented
reverse-engineering session. Over Bluetooth the battery is available through Windows (previous section).

## Other HID devices on the host (not targets)

- 046D:C232: Logitech keyboard-usage device, product name unreadable. Not identified.
- 0B05:19B6: ASUS N-KEY (laptop keyboard).
- 2808:0106: I2C HID (touchpad/touch).
