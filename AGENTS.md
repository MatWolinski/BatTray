# Peritray — agent guide

Shared instructions for all AI coding agents (Claude Code, Codex, Gemini CLI, etc.).
Keep this file as the single source of truth. `CLAUDE.md` imports it.

## What this project is

Peritray is a lightweight Windows tray application that shows battery levels and
basic settings for wireless peripherals (mouse, keyboard, headphones) and lets the
user choose which devices appear and how. It replaces heavy vendor software such as
Logitech G HUB, in the same spirit as G-Helper replacing ASUS Armoury Crate.

## Target devices (initial)

| Device | Connection | Expected approach | Status |
|---|---|---|---|
| Logitech G502 (wireless, Lightspeed) | Logitech receiver, HID | HID++ 2.0, battery via feature 0x1004 / 0x1000 (verify against Solaar) | Priority 1 |
| Aula keyboard | model unknown | standard HID battery report if present, otherwise not supported | Needs model |
| Sennheiser Momentum 4 | Bluetooth via Creative USB dongle | check for GATT Battery service (0x180F); otherwise reverse engineering | Needs probe |

Device support is added per driver. Never assume a device works; probe it first and
record the result in `docs/devices.md` (create it when the first probe is done).

## Architecture

- `src/Peritray.Core/`: device drivers and battery/settings logic. No UI references.
  - `Drivers/` one class per protocol or vendor (`IPeripheralDriver`).
  - Core must stay testable without hardware.
- `src/Peritray.Windows/`: tray application (WinForms `NotifyIcon`), one tray icon per
  selected device, rendered dynamically with the battery percentage.
- `src/Peritray.Core.Tests/`: unit tests, including parsers for protocol frames.

Windows-first. Keep Core free of Windows-only types so a future cross-platform UI is
possible, but do not build cross-platform support now.

Stack: C# / .NET 8. HID access via HidSharp (or an equivalent); Bluetooth via
WinRT `Windows.Devices.Bluetooth` where needed. No Electron, no heavy frameworks.

## Conventions

- Code, identifiers, comments, and commit messages: English.
- User-facing UI strings: Polish, kept in one resource file so they can be changed.
- Small, focused commits. Describe the why in the message.
- Every commit message ends with:
  `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>`
- Pull request descriptions end with:
  `🤖 Generated with [Claude Code](https://claude.com/claude-code)`

## Safety rules for device code

- Read-only by default. A probe must only read, never write.
- Any write to a device (DPI, RGB, profile, firmware-adjacent commands) must be an
  explicit user action in the UI, never a background side effect.
- Never write to firmware or flash memory. Never send unknown command IDs to a device
  except during a deliberate, documented reverse-engineering session.
- Keep reverse-engineering notes and captured packets in `docs/protocols/`, without
  any personal identifiers (serial numbers, MAC addresses) — redact them.
- Do not store secrets or account credentials in the repo.

## Working with this repo

- Build: `dotnet build` from the repo root (once the solution exists).
- Test: `dotnet test`.
- Before claiming a device feature works, verify it on real hardware or say clearly
  that it is untested.
- If a device behaves differently than documented, update `docs/devices.md` rather
  than guessing in code.

