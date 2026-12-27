# Installer and autostart takeover: design

## Intent
After a restart an old copy (0.1.1) started, although 0.1.15 had been run from another folder. There should be
one installed copy that starts with Windows, and a normal way to remove it.

## Goals
- `BatTray-<version>-setup.exe` on every release: per-user (no admin), installs to
  `%LOCALAPPDATA%\Programs\BatTray`, adds the Start menu entry and an entry in "Installed apps" with uninstall.
- A newer copy run from elsewhere takes over "start with Windows".

## Non-goals
Code signing, winget, Scoop, installing for all users, changing how the in-app update downloads.

## Approaches
- **Inno Setup installer (chosen):** standard install and uninstall; one more build step in the release.
- The app installs itself: a single file, but copying and uninstalling would be our code to maintain.
- **Autostart fix only (chosen as an addition):** tiny, but no install or uninstall.

## Design
- `installer/BatTray.iss`, built in `release.yml` from the published folder; published with its SHA-256.
  The zip stays, because the in-app update uses it.
- The installer asks a running BatTray to be closed (mutex `Local\BatTray`), offers to start it at the end,
  and does not turn autostart on; that stays the checkbox in the app.
- Uninstall removes the program, the Start menu entry and the autostart value. Settings in `%APPDATA%\BatTray`
  are kept.
- Autostart: on start, if it is on and points to a missing file or to an older version, point it at the running
  copy and show the existing kind of message. Never turn it on by itself. Development builds (`0.0.0-dev`)
  never take over from a release.
- The Start menu entry follows the same rule, so running an old stray copy no longer repoints it.
- After an in-app update of the installed copy, update the version shown in "Installed apps".
- The version comparison lives in Core with unit tests.
- README: install and uninstall sections.

## Check before calling it done
On real Windows: install over the existing 0.1.1 folder, restart, confirm the new version starts; run an older
zip and confirm autostart stays; run a newer one and confirm it takes over; uninstall.
