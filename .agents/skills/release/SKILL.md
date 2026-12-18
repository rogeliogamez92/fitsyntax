---
name: release
description: >-
  Build, verify, tag, and publish a public FitSyntax Android Release APK
  (Profiled AOT + R8) to GitHub Releases without leaking personal workout
  history or deploying to a connected phone.
---

# FitSyntax Release Publishing

Use `scripts/publish-release.ps1` to safely cut a versioned public release of FitSyntax.

## What the script guarantees

1. **No personal history leaked:** Refuses to run if `src/Resources/Seed/fitnotes_seed.csv` contains any workout rows beyond the CSV header.
2. **Zero-deploy safety:** Only builds/publishes locally — never installs or touches a connected Android phone.
3. **Dual-target verification:** Builds both `net10.0-android` and `net10.0-windows10.0.19041.0` (Debug) before publishing the signed Release APK (Profiled AOT + R8).
4. **Clean artifact naming:** Copies the signed APK to `%TEMP%\fitsyntax-release\FitSyntax-v<Version>.apk` without polluting the repo.
5. **Tag & GitHub Release:** Creates and pushes the annotated tag `v<Version>` to `origin`, then creates the GitHub Release and uploads the APK if `gh` CLI is installed and authenticated.

## Usage

```powershell
# Full release build + tag + GitHub Release publish
powershell -ExecutionPolicy Bypass -File scripts\publish-release.ps1 -Version "0.1"

# Dry run (runs seed check only, prints planned commands)
powershell -ExecutionPolicy Bypass -File scripts\publish-release.ps1 -Version "0.1" -DryRun

# Re-tag/publish using an already-built Release APK
powershell -ExecutionPolicy Bypass -File scripts\publish-release.ps1 -Version "0.1" -SkipBuilds

# Include custom release notes
powershell -ExecutionPolicy Bypass -File scripts\publish-release.ps1 -Version "0.2" -NotesFile "path\to\notes.md"
```

## One-time setup for automated GitHub Release upload

If `gh` CLI is not installed yet:

```powershell
winget install --id GitHub.cli
gh auth login
```

Without `gh`, the script still verifies, builds, copies the signed APK, pushes the tag, and prints the exact GitHub URL where you can attach the APK.
