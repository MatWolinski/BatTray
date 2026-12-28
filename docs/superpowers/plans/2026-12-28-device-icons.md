# Device Icon Choice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the user pick the icon shown next to each device on the taskbar widget.

**Architecture:** Core stores the choice per reported device name and resolves choice + detected kind into the glyph to draw. Windows draws glyphs in one place, used by both the widget and the picker in the row's edit mode.

**Tech Stack:** C# / .NET 8, WinForms, GDI+, xUnit. Build and test with `~/.dotnet/dotnet`.

**Spec:** `docs/superpowers/specs/2026-12-28-device-icons-design.md`

## Global Constraints

- Choices: Automatic, mouse, keyboard, headset, gamepad, speaker, no icon. Unrecognised under Automatic = question mark.
- No Windows types in Core. UI strings go in `Strings.resx` (Polish) and `Strings.English.resx`.
- Commit messages in English, ending with `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>`.

## Review Focus

- A settings file with an icon name this version does not know (hand edit, downgrade): that device is Automatic, every other setting survives (Task 1 test).
- A numeric icon value such as `"99"`: Automatic, not an invisible icon (Task 1 test).
- Opening the picker must not close the settings panel or end the name edit (Task 2, Windows check).
- Picker text stays readable on hover in the dark theme (Task 2, Windows check).
- Gamepad and speaker stay recognisable at 100% and 150% scaling and do not overlap the number (Task 2, Windows check).

---

### Task 1: Icon choice in Core

**Files:**
- Create: `src/BatTray.Core/DeviceIcon.cs`, `src/BatTray.Core.Tests/DeviceIconTests.cs`
- Modify: `src/BatTray.Core/BatTraySettings.cs`

**Interfaces:**
- Produces:
  - `enum DeviceIcon { Auto, Mouse, Keyboard, Headset, Gamepad, Speaker, None }`
  - `enum DeviceGlyph { Mouse, Keyboard, Headset, Gamepad, Speaker, Question }`
  - `static DeviceGlyph? DeviceIcons.Resolve(DeviceIcon icon, DeviceKind detected)` (null = draw nothing)
  - `Dictionary<string, string> BatTraySettings.Icons` (strings, so an unknown value cannot fail the whole load)
  - `DeviceIcon BatTraySettings.IconFor(string device)`, `void BatTraySettings.SetIcon(string device, DeviceIcon icon)` (`Auto` removes the entry)

- [ ] **Step 1: Write the failing tests** in `DeviceIconTests.cs`

```csharp
namespace BatTray.Core.Tests;

public sealed class DeviceIconTests
{
    [Theory]
    [InlineData(DeviceIcon.Auto, DeviceKind.Mouse, DeviceGlyph.Mouse)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Keyboard, DeviceGlyph.Keyboard)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Headset, DeviceGlyph.Headset)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Unknown, DeviceGlyph.Question)]
    [InlineData(DeviceIcon.Auto, DeviceKind.Other, DeviceGlyph.Question)]
    [InlineData(DeviceIcon.Gamepad, DeviceKind.Mouse, DeviceGlyph.Gamepad)]
    [InlineData(DeviceIcon.Speaker, DeviceKind.Unknown, DeviceGlyph.Speaker)]
    [InlineData(DeviceIcon.None, DeviceKind.Mouse, null)]
    public void Resolve(DeviceIcon icon, DeviceKind kind, DeviceGlyph? expected) =>
        Assert.Equal(expected, DeviceIcons.Resolve(icon, kind));

    [Fact]
    public void SetIcon_Stores_AndAutoRemoves()
    {
        var s = new BatTraySettings();
        s.SetIcon("Pad", DeviceIcon.Gamepad);
        Assert.Equal(DeviceIcon.Gamepad, s.IconFor("Pad"));
        s.SetIcon("Pad", DeviceIcon.Auto);
        Assert.Empty(s.Icons);
    }

    [Theory]
    [InlineData("Toaster")]
    [InlineData("99")]
    [InlineData("")]
    [InlineData(null)]
    public void IconFor_UnknownValue_IsAuto(string? stored)
    {
        var s = new BatTraySettings { Icons = { ["X"] = stored! } };
        Assert.Equal(DeviceIcon.Auto, s.IconFor("X"));
    }

    [Fact]
    public void Normalize_NullIcons_BecomesEmpty() =>
        Assert.Empty(new BatTraySettings { Icons = null! }.Normalize().Icons);
}
```

- [ ] **Step 2:** `~/.dotnet/dotnet test` fails: `DeviceIcon` is not defined.
- [ ] **Step 3:** Implement the interfaces above. `IconFor` uses `Enum.TryParse` plus `Enum.IsDefined`; `Normalize` adds `Icons ??= new();`.
- [ ] **Step 4:** `~/.dotnet/dotnet test` passes.
- [ ] **Step 5:** Commit: "Store a chosen icon per device".

### Task 2: Draw and pick icons

**Files:**
- Create: `src/BatTray.Windows/DeviceGlyphs.cs`
- Modify: `TaskbarWidget.cs`, `TrayContext.cs`, `SettingsPanel.cs`, `DeviceRow.cs`, `Strings.resx`, `Strings.English.resx` (all in `src/BatTray.Windows/`), `README.md`

**Interfaces:**
- Consumes: Task 1.
- Produces:
  - `static void DeviceGlyphs.Draw(Graphics g, DeviceGlyph glyph, float s, int h, Color color, float width)`
  - `static float DeviceGlyphs.SlotWidth(DeviceGlyph glyph, float s)`: 18 for keyboard and gamepad, 13 otherwise, times `s`, rounded
  - `WidgetItem.Kind` becomes `DeviceGlyph? Glyph`
  - `SettingsPanel` takes `Func<string, DeviceKind> kindOf` after `liveText`
  - `DeviceRow` takes `DeviceKind kind, Func<DeviceIcon> icon, Action<DeviceIcon> setIcon`

- [ ] **Step 1:** Move `DrawDeviceGlyph` and `RoundedRect` from `TaskbarWidget` to `DeviceGlyphs`, replacing `HasGlyph`. Add gamepad (rounded body, d-pad cross, two dots), speaker (box with cone and one sound arc) and question mark (stroked hook and dot), all with the same pen and accent colour.
- [ ] **Step 2:** `TrayContext.Render` sets `Glyph = DeviceIcons.Resolve(_settings.IconFor(d.Name), d.Kind)`. Pass `kindOf` from `_devices`.
- [ ] **Step 3:** In `DeviceRow`, edit mode gets an icon button at x = 0; the editor moves right by one button width. The button's image is the glyph for the pending choice (a dash for none). It opens a `ContextMenuStrip` listing the seven choices with glyph images, the current one checked, using a `ToolStripProfessionalRenderer` whose colour table matches the panel's `back`, `field` and `fg`.
- [ ] **Step 4:** The pending choice starts from `icon()` in `BeginEdit`. `Finish` calls `setIcon` whenever `newName` is not null (accept, reset name, Enter, focus leaving, panel closing) and never on cancel. In `SettingsPanel`, `setIcon` is `_settings.SetIcon(device, value); _changed();`.
- [ ] **Step 5:** Add to both resource files `PanelIcon`, `IconAuto`, `IconMouse`, `IconKeyboard`, `IconHeadset`, `IconGamepad`, `IconSpeaker`, `IconNone`. Polish: Ikonka, Automatyczna, Mysz, Klawiatura, Słuchawki, Pad, Głośnik, Bez ikonki. English: Icon, Automatic, Mouse, Keyboard, Headset, Gamepad, Speaker, No icon.
- [ ] **Step 6:** In `README.md`, add to the panel list: "pick a device's icon after pressing the pencil".
- [ ] **Step 7:** `~/.dotnet/dotnet build` has 0 warnings and `~/.dotnet/dotnet test` passes. Commit: "Let the user choose a device's icon".
- [ ] **Step 8 (user, on Windows):** check the last three Review Focus lines, and that accept keeps and cancel drops the pick. Until then the UI is untested.
