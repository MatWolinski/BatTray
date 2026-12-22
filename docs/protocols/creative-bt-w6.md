# Creative BT-W6 dongle (041E:3132) with a Sennheiser Momentum 4: passive captures

Status: **no battery value identified. Nothing was written to the dongle or the headset.**

Method: `tools/probe_hidpp.py --listen 041E:3132 --seconds N`, read-only. It listens only to interfaces with a
vendor-defined usage; keyboards, mice and consumer-control interfaces are skipped. The headset was playing through
the dongle. The Bluetooth address that appears in the frames is redacted below (`<ADDR>`).

## What was seen

Of the interfaces listened to (`FF00:0001`, `FF00:0003`, `FF01:0001`), only **`FF01:0001`** produced traffic
(input report id 3, 64 data bytes). The other two stayed silent.

Nothing was sent by the device on its own while idle, nor when the headset's volume, ANC/transparency or
play/pause controls were used (the volume buttons change the Windows system volume through the standard consumer
control interface, which is not listened to). Traffic appears **only when the headset is switched off and on**.

## Frame shape (a hypothesis from the bytes, not a known protocol)

`03 5A 6B <len> <type> <sub> <data...>`, zero-padded to 64 bytes. `03` is the report id, `5A 6B` a constant header.

| Type | Sub | Example (after the report id) | Reading |
|---|---|---|---|
| `06` | `06`, `08`, `0A`, `0B` | `5A 6B 29 06 08 <ADDR:6> 20 "MOMENTUM 4" 00...` | device info: 6 bytes that look like the headset's Bluetooth address, `20`, a 32-byte name field (len `0x29` = 9 + 32). The sub byte varies between bursts and looks like an event code. |
| `06` | `03` | `5A 6B 29 06 03 00 00 ...` | same length, all zeros: looks like an empty entry |
| `09` | `0C` | `5A 6B 06 09 0C 40 00 ...` | state; value `0x40` in every burst of both captures |
| `09` | `0D` | `5A 6B 03 09 0D 00 ...` | state; `0x00` |
| `09` | `0E` | `5A 6B 06 09 0E 07 00 ...` | state; `0x07` |
| (other) | | `5A 02 0A 6B 80 09 00 ...` | seen once, right after switching the headset off; different shape, meaning unknown |

## Is any of it the battery?

**No.** `09/0C = 0x40` (64) was the only candidate. With the headset at **more than 80 %** (read over direct
Bluetooth) it still reported `0x40`, so it is not the battery. It may be a volume or other state; that was not
determined (it does not matter for the battery).

## Open

A battery value, if the dongle has one, would be given in reply to a request on `FF01:0001` (or another vendor
interface). Finding that request needs a deliberate, documented reverse-engineering session. The less intrusive way
is to capture the USB traffic of a vendor application that shows the headset's battery through the dongle
(USBPcap and Wireshark), instead of guessing commands to send. Not done: it is not known whether such an
application exists.

Checked 2026-12-22: the Creative app (Device and Bluetooth Devices pages, Bluetooth Pairing) shows no headset
battery, so there is no application to capture. The dongle stays unsupported unless a reverse-engineering session
with unknown commands is explicitly approved.
