---
name: seed-fitnotes
description: >-
  Populate, inspect, or clear FitSyntax's embedded FitNotes seed CSV
  (src/Resources/Seed/fitnotes_seed.csv) for personal local/device deploys
  without leaking personal workout history into git commits or public releases.
---

# FitSyntax FitNotes Seed Management

Use `scripts/seed-fitnotes.ps1` to seed FitSyntax with your FitNotes CSV export for local Windows preview or personal Android device deploys, and to clear it back to header-only before committing or publishing a public release.

## Commands

```powershell
# Seed from default Downloads\FitNotes_Export.csv (July 2026 onward)
powershell -ExecutionPolicy Bypass -File scripts\seed-fitnotes.ps1

# Seed from a custom CSV path and/or cutoff date
powershell -ExecutionPolicy Bypass -File scripts\seed-fitnotes.ps1 -CsvPath "C:\Users\rogel\Downloads\FitNotes_Export.csv" -Since "2026-07-01"

# Check whether fitnotes_seed.csv is currently seeded or clean
powershell -ExecutionPolicy Bypass -File scripts\seed-fitnotes.ps1 -Status

# Clear personal rows back to header-only (required before committing or running publish-release.ps1)
powershell -ExecutionPolicy Bypass -File scripts\seed-fitnotes.ps1 -Clear
```

## Workflow & Safety Rules

1. **Personal deploy flow:**
   - Run `scripts\seed-fitnotes.ps1` to populate `src/Resources/Seed/fitnotes_seed.csv`.
   - If the script warns about unmapped exercises or categories, optionally add icon/accent mappings in `src/Services/FitNotesSeedLoader.cs`.
   - Build and deploy to your phone (e.g., via `scripts/install-android.ps1` or `android-device-test`).
   - Run `scripts\seed-fitnotes.ps1 -Clear` afterward so personal workout history stays out of git and `scripts/publish-release.ps1` stays unblocked.
2. **How the app consumes the seed:**
   - `src/Resources/Seed/fitnotes_seed.csv` is embedded as an `<EmbeddedResource>` in `src/FitSyntax.csproj`.
   - On startup, `WorkoutStore` loads `fitsyntax-data.json` from `FileSystem.AppDataDirectory`; if missing or `SchemaVersion < 2`, `WorkoutSeedData.Populate` reads `fitnotes_seed.csv` synchronously via `FitNotesSeedLoader`.
   - When `fitnotes_seed.csv` is header-only, the app cleanly falls back to the built-in default exercise catalog and empty workout history.
3. **Never commit personal workout rows:**
   - Always confirm `scripts\seed-fitnotes.ps1 -Status` reports `CLEAN` before `git commit` / `git push` or running `scripts\publish-release.ps1`.
