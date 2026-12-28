# Choosing a device icon

Status: approved in conversation, 2026-12-28.

## Intent

Let the user pick the icon shown next to each device's percentage on the taskbar widget, to correct a
wrong guess or to tell devices apart.

## Goals

- Per-device choice: Automatic, mouse, keyboard, headset, gamepad, speaker, no icon.
- Automatic keeps today's detection; a device that is not recognised gets a question mark.
- Gamepad and speaker are new drawings in the same outline style and status colours.

## Non-goals

- The notification-area icon (the BatTray logo).
- User-supplied image files.
- Detecting gamepads or speakers automatically.

## Behaviour

- In a row's edit mode (pencil), a button left of the name shows the current icon and opens the list.
- Accept saves the icon together with the name; cancel drops both.
- The reset-name button restores only the name; "Automatic" restores the icon.
- The choice is stored in the settings by the device's reported name and applies to the widget at once.
- Existing settings files have no choices and load as Automatic.
- New UI strings go in the Polish and English resources.

## Approaches

1. **Button that opens a list (chosen).** Every option is visible; needs a small popup.
2. Button that cycles through icons. Less code, but up to seven clicks and the options are hidden.
3. Custom image files. Most flexible, but needs file handling and loses the status colours.

## Left to the builder

The popup's exact layout and the shapes of the new drawings.
