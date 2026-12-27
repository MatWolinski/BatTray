# First public release: design

## Intent
Let other people download and install BatTray without building it.

## Goals
- A zip on GitHub Releases, built automatically when a `v*` tag is pushed (first: `v0.1.0`).
- README explains installation and that the binary is unsigned.

## Non-goals
Code signing, Scoop, winget, Chocolatey, an installer, auto-update inside the app.

## Constraints
- Windows only (win-x64).
- The repository has to be public. The owner changes the visibility.
- Unsigned: Smart App Control blocks the app; SmartScreen may warn.

## Approaches
- **GitHub Releases only (chosen):** least work, manual download and update. Few users are expected.
- Releases plus Scoop: one command to install and update, costs one manifest.
- Releases, Scoop and winget: widest reach, needs review by Microsoft and is better done with signing.

## Parts
- `.github/workflows/release.yml`: on a `v*` tag, on a Windows runner: run tests, publish a self-contained
  single-file win-x64 build (no .NET install needed), zip it with `LICENSE`, create the release with the zip
  and its SHA-256.
- `README.md`: how to install, the unsigned-binary note.

## Check before calling it done
- Download the released zip on real Windows, run it, and check "Start with Windows".
