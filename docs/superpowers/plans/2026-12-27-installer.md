# Installer and Autostart Takeover Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One installed copy of BatTray that starts with Windows and can be uninstalled.

**Architecture:** An Inno Setup script packages the published folder in the release workflow. A pure rule in Core
decides when the running copy takes over autostart and the Start menu entry from another one.

**Tech Stack:** C# / .NET 8, xUnit, Inno Setup 6, GitHub Actions.

**Spec:** docs/superpowers/specs/2026-12-27-installer-design.md

## Global Constraints

- Per-user, no admin; install directory `%LOCALAPPDATA%\Programs\BatTray`.
- Release assets: the existing zip and `.sha256` unchanged, plus `BatTray-<tag>-setup.exe` and its `.sha256`.
- Never turn autostart on by itself. `0.0.0-dev` never takes over from a release.
- Settings in `%APPDATA%\BatTray` survive uninstall.
- UI strings in Polish and English resource files; code and comments in English.
- Commits end with `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>`.

## Review Focus

- Same version in two folders: nothing moves (Task 1 test).
- Target version unreadable or with a `+hash` suffix: a release takes over from unreadable; the suffix is ignored (Task 1 test).
- Upgrading with BatTray running: the installer asks to close it (Task 3 check).
- In-app update after installing: still works in the installed folder, uninstall removes everything (Task 3 check).
- Autostart value not written by us (unquoted): left alone (Task 1 test).

---

### Task 1: The takeover rule

**Files:**
- Modify: `src/BatTray.Core/AutostartCommand.cs`
- Test: `src/BatTray.Core.Tests/AutostartCommandTests.cs`

**Interfaces:**
- Produces: `static bool AutostartCommand.IsOlder(string? targetVersion, string runningVersion)`:
  true when the running version parses and is greater than the target's, or the target's does not parse.
  Anything from `+` on is ignored.

- [ ] **Step 1: Write the failing test**

```csharp
[Theory]
[InlineData("0.1.1", "0.1.15", true)]
[InlineData("0.1.15", "0.1.1", false)]
[InlineData("0.1.15", "0.1.15", false)]
[InlineData("0.1.1+abc", "0.1.15+def", true)]
[InlineData("0.0.0-dev", "0.1.15", true)]
[InlineData(null, "0.1.15", true)]
[InlineData("0.1.1", "0.0.0-dev", false)]
public void IsOlder_ComparesReleaseVersions(string? target, string running, bool older) =>
    Assert.Equal(older, AutostartCommand.IsOlder(target, running));
```

The existing `IsStale` test with the unquoted command keeps covering foreign values.

- [ ] **Step 2:** `dotnet test` fails: `IsOlder` is not defined.
- [ ] **Step 3:** Implement `IsOlder` with `Version.TryParse`.
- [ ] **Step 4:** `dotnet test` passes.
- [ ] **Step 5:** Commit: "Decide when a newer copy takes over".

### Task 2: Autostart, Start menu and installed version

**Files:**
- Modify: `src/BatTray.Windows/Autostart.cs`, `StartMenuShortcut.cs`, `TrayContext.cs`, `Strings.resx`, `Strings.English.resx`
- Create: `src/BatTray.Windows/InstalledCopy.cs`

**Interfaces:**
- Consumes: `AutostartCommand.IsStale`, `AutostartCommand.IsOlder`.
- Produces: `static string? Autostart.Repair()` returning the message's resource key
  (`"AutostartRepaired"`, `"AutostartTakenOver"`) or null; `static void InstalledCopy.UpdateVersion()`.

- [ ] **Step 1:** `Repair`: stale gives `AutostartRepaired` as today. Otherwise, if the command starts with a quote
  and `IsOlder(FileVersionInfo.GetVersionInfo(firstQuotedPath).ProductVersion, Application.ProductVersion)`,
  call `Set(true)` and return `AutostartTakenOver`. `TrayContext` shows `Strings.Get(key)` with the exe path.
- [ ] **Step 2:** Add `AutostartTakenOver`:
  PL "Autostart wskazywał starszą wersję. BatTray będzie teraz uruchamiany z {0}",
  EN "Start with Windows pointed to an older version. BatTray will now start from {0}".
- [ ] **Step 3:** `StartMenuShortcut.Ensure`: keep an existing shortcut whose target exists unless
  `IsOlder(target's version, running)`. Update the class summary.
- [ ] **Step 4:** `InstalledCopy.UpdateVersion`: in
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\BatTray_is1`, if `InstallLocation` (trailing
  backslash trimmed) equals the running exe's folder, set `DisplayVersion` to `Application.ProductVersion`.
  Never create the key; never throw. Call it next to `StartMenuShortcut.Ensure()`.
- [ ] **Step 5:** `dotnet build` with 0 warnings, `dotnet test` passes. Commit: "Let a newer copy take over autostart".

### Task 3: Installer, release and README

**Files:**
- Create: `installer/BatTray.iss`
- Modify: `.github/workflows/release.yml`, `README.md`

**Interfaces:**
- Consumes: registry key name `BatTray_is1` (so `AppId=BatTray`).
- Produces: `ISCC.exe /DVersion=<x.y.z> /DSourceDir=<publish folder> installer\BatTray.iss` writes
  `installer\Output\BatTray-v<x.y.z>-setup.exe`.

- [ ] **Step 1:** Write the script: `AppId=BatTray`, `AppName=BatTray`, `AppVersion={#Version}`,
  `UninstallDisplayName=BatTray`, `PrivilegesRequired=lowest`, `DefaultDirName={localappdata}\Programs\BatTray`,
  `DisableDirPage=yes`, `DisableProgramGroupPage=yes`, `ArchitecturesAllowed=x64compatible`,
  `AppMutex=Local\BatTray`, icon `{userprograms}\BatTray`, languages Polish and English, a `[Run]` entry to
  start the app (`postinstall nowait skipifsilent`), `[UninstallDelete]` for `BatTray.Windows.exe.old` and
  `.new`, and `[Code]` that deletes the `BatTray` value under the Run key on uninstall.
- [ ] **Step 2:** In `release.yml`, after the zip: `choco install innosetup -y --no-progress`, run ISCC
  (`MSYS_NO_PATHCONV=1`, since the step runs in bash), write the `.sha256`, add both files to `gh release create`.
  Add `installer/Output/` to `.gitignore`.
- [ ] **Step 3:** README: Install leads with the setup exe (zip stays as the portable way); Uninstall says
  "Installed apps", with the manual steps kept for the zip.
- [ ] **Step 4:** Publish as `release.yml` does (`-p:Version=0.1.16`) and compile with ISCC on Windows
  (ask the user before installing Inno Setup there). Expected: the setup exe is produced without warnings.
- [ ] **Step 5:** The user checks on Windows: install over the 0.1.1 folder while it runs (asked to close);
  restart starts the new version; an older zip leaves autostart alone, a newer one takes it over; uninstall
  removes program, shortcut and autostart and keeps settings. Smart App Control must be off.
- [ ] **Step 6:** Commit: "Add an installer to the releases".

The in-app update inside an installed copy can only be checked once a release newer than the installed one
exists; report it as untested until then.
