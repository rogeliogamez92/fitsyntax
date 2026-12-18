---
name: smoke-test
description: >-
  Build, launch, drive, and visually smoke-test the FitSyntax MAUI app using
  the Windows portrait preview (412x915) completely in the background — zero
  mouse movement, zero focus stealing — via the Windows DEBUG Named Pipe bridge
  and DPI-aware PrintWindow screenshots.
---

# FitSyntax Windows Preview Smoke Test

Run an interactive end-to-end smoke test against FitSyntax's Windows portrait preview (`net10.0-windows10.0.19041.0`, `412 × 915`). This mirrors Android's bottom `TabBar` and layout 1:1 without needing an Android emulator.

> [!TIP]
> **100% background-safe:** The driver talks to `WindowsSmokeTestBridge` (`src/Platforms/Windows/WindowsSmokeTestBridge.cs`, compiled only in `WINDOWS && DEBUG`) over a local Named Pipe (`FitSyntaxSmokePipe`) and captures screenshots via DPI-aware `PrintWindow(PW_RENDERFULLCONTENT)`. It **never moves the mouse or steals focus**, and works even while the FitSyntax window is completely behind other windows (as long as it is not minimized).

## App Map (Routes & Screens)

FitSyntax has **4 root tabs** (rendered in `BasePage`'s Windows bottom tab bar) and **3 sub-pages** (rendered with `SubPageHeaderBar` and no bottom tab bar):

| Screen | Route | Key Controls / Elements |
| :--- | :--- | :--- |
| **Start** (`TodayPage`) | `//start` | `AppHeaderBar` (`FitSyntax`, today's date, 3-dot menu), `Recommended for today` hero card, `Start Routine (...)`, `By Split` / `By Muscle` segmented toggle, `+  Empty Workout` |
| **Live Log** (`LiveWorkoutPage`) | `//live` | `ACTIVE SESSION`, routine title, exercise count, exercise cards (`KineticListCard`), `+  ADD EXERCISE`, sticky `Finish Workout` footer |
| **History** (`HistoryPage`) | `//history` | `List` / `Calendar` segmented toggle; `Recent Workouts` grouped list; `MonthCalendarView` (`<` / `>` month nav, day selection showing workout card or `Rest Day • No workout logged`) |
| **Library** (`LibraryPage`) | `//library` | Search entry (`Search routines...` / `Search exercises...`), `Routines` / `Exercises` toggle, category `FilterChipBar`, section count badge, `+  New Routine` / `+  New Exercise` footer |
| **Exercise Focus** (`ExerciseFocusPage`) | `exercise-focus` | `SubPageHeaderBar` + Back, `LAST:` & PR trophy badge, `WEIGHT` (`LB`) & `REPS` (`COUNT`) steppers, sets table (`SET`, `PREV`, `LB`, `REPS`, tap to select, long-press to delete), `+  Add Set`, `Next Exercise  →` |
| **Exercise Picker** (`ExercisePickerPage`) | `exercise-picker` | `SubPageHeaderBar` (`Add Exercise`) + Back, `Search exercises...`, category `FilterChipBar`, tap card to add & pop back, `+  Create Custom Exercise` |
| **Settings** (`SettingsPage`) | `settings` | `Data & Backup` card, `Last export:`, `Export Backup`, `Import Backup`, Back button |

## 1. Prerequisites & Build

1. Build the Windows preview target (required before launching):
   ```powershell
   dotnet build src\FitSyntax.csproj -c Debug -f net10.0-windows10.0.19041.0
   ```
2. (Optional, recommended before final sign-off) Verify the canonical Android target compiles with 0 warnings/errors:
   ```powershell
   dotnet build src\FitSyntax.csproj -c Debug -f net10.0-android
   ```
3. **Launch as a background daemon:** Start `FitSyntax.exe` with `IsDaemon: true` using `run` (which wraps `Start-Process -Wait` so the command's Windows Job Object does not immediately terminate `FitSyntax.exe` when the command returns):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .agents\skills\smoke-test\scripts\win-ui-driver.ps1 run
   ```
4. **Preserve local data (optional for destructive flows):** FitSyntax persists data to `%LOCALAPPDATA%\User Name\com.fitsyntax.app\Data\fitsyntax-data.json` (unpackaged Windows MAUI). Before running flows that call `Finish Workout` or create custom items, copy that file to `$env:TEMP\fitsyntax-data.backup.json` and restore it after `stop`.

## 2. Background UI Driver Commands

Use `.agents/skills/smoke-test/scripts/win-ui-driver.ps1`:

```powershell
$d = ".agents\skills\smoke-test\scripts\win-ui-driver.ps1"
$out = "$env:TEMP\fitsyntax-smoke"

# Lifecycle & diagnostics
powershell -ExecutionPolicy Bypass -File $d status
powershell -ExecutionPolicy Bypass -File $d ping
powershell -ExecutionPolicy Bypass -File $d state
powershell -ExecutionPolicy Bypass -File $d tree
powershell -ExecutionPolicy Bypass -File $d stop

# Capture PNG screenshot (works even behind other windows; DPI-aware)
powershell -ExecutionPolicy Bypass -File $d screenshot -OutPath "$out\01-start.png"

# Navigate & interact (zero mouse movement, zero focus stealing)
powershell -ExecutionPolicy Bypass -File $d nav -Route "//live"
powershell -ExecutionPolicy Bypass -File $d nav -Route "settings"
powershell -ExecutionPolicy Bypass -File $d nav -Route ".."
powershell -ExecutionPolicy Bypass -File $d tap -Text "By Muscle"
powershell -ExecutionPolicy Bypass -File $d tap -Text "Exercises" -Exact
powershell -ExecutionPolicy Bypass -File $d type -Text "Bench" -Placeholder "Search"
powershell -ExecutionPolicy Bypass -File $d type -Clear -Placeholder "Search"
powershell -ExecutionPolicy Bypass -File $d scroll -Y 300
```

**Tips:**
- Use `tree` to see every visible `Button`, `Entry`, `Label`, and tap-enabled view on the current page.
- `tap` prefers exact text matches before substring matches; pass `-Exact` to require an exact match or `-Index <n>` to pick the Nth match.
- Use `type -Clear -Placeholder "Search"` to clear an `Entry` (PowerShell 5.1 drops empty `-Text ""` args when invoked via `powershell -File`).
- **Crash diagnostics:** If `FitSyntax.exe` exits unexpectedly during a run, check `$env:TEMP\fitsyntax-crash.log` — `WindowsSmokeTestBridge` automatically writes unhandled WinUI/MAUI exceptions and full stack traces there.
- **Serilog perf check:** Inspect the latest rolling log at `%LOCALAPPDATA%\User Name\com.fitsyntax.app\Data\logs\fitsyntax-*.log` after a run to verify perf invariants (`BasePage` template built **1×** per page, `WorkoutStore` preload `<10ms`, `History` rebuilt **1×**).
- After every major navigation or state change, capture a `screenshot` and inspect it visually with `read_file` to catch rendering bugs (clipped text, broken theme contrast, missing `FitSyntaxIcons` glyphs/tofu boxes, stray tab bars).

## 3. Smoke Test Suites

Choose **Quick Smoke** for routine sanity checks, or **Full Smoke** after navigation, layout, or data-store refactors.

### Quick Smoke (~1 minute)
1. **Launch & Start (`TodayPage`)**
   - Launch via `run` (`IsDaemon: true`), wait ~2s, verify `status` and `ping` return `route='//start'` and `page='TodayPage'`.
   - Screenshot `01-start.png`: verify `FitSyntax` header, date, `Recommended for today`, and bottom tab bar (`Start`, `Live Log`, `History`, `Library`).
   - `tap -Text "By Muscle"` → screenshot `01b-start-muscle.png` → verify muscle group cards render; `tap -Text "By Split"` to return.
2. **Tab Sweep**
   - `tap -Text "Live Log"` (or `nav -Route "//live"`) → screenshot `02-live.png` → verify `ACTIVE SESSION`, exercise list, `Finish Workout`.
   - `tap -Text "History"` → screenshot `03-history.png` → `tap -Text "Calendar"` → screenshot `04-history-calendar.png` → verify month grid and selected-day detail card.
   - `tap -Text "Library"` → screenshot `05-library.png` → `tap -Text "Exercises" -Exact` → screenshot `05b-library-exercises.png` → verify search placeholder updates to `Search exercises...` and footer updates to `+  New Exercise`.
3. **Sub-Page Roundtrips**
   - Return to `Live Log`, `tap` the first exercise card (find its name via `tree`) → screenshot `06-exercise-focus.png` → verify `SubPageHeaderBar`, bottom tab bar is hidden, `WEIGHT`/`REPS` steppers and sets table render.
   - `nav -Route ".."` to return to `Live Log` and verify bottom tab bar reappears.
   - `nav -Route "settings"` → screenshot `07-settings.png` → verify `Data & Backup`, `Export Backup`, `Import Backup`, and hidden bottom tab bar → `nav -Route ".."`.
4. **Cleanup**
   - Run `stop` (and cancel the daemon task if still active) and verify no `FitSyntax` process remains.

### Full Smoke (adds interactive mutations & edge cases)
Run everything in **Quick Smoke**, plus:
5. **Start a Routine & Log Sets (`TodayPage` → `LiveWorkoutPage` → `ExerciseFocusPage`)**
   - On `Start`, `tap -Text "Start Routine"` → verify navigation to `Live Log` with the selected routine title and exercises.
   - Open an exercise:
     - `tap -Text "+" -Index 0` (WEIGHT) and `tap -Text "+" -Index 1` (REPS); confirm active set row updates via `tree` / `screenshot`.
     - `tap -Text "+  Add Set"`; confirm a new set row is appended.
     - `tap -Text "Next Exercise"`; confirm header advances to the next exercise.
6. **Add Exercise (`ExercisePickerPage`)**
   - On `Live Log`, `tap -Text "+  ADD EXERCISE"`.
   - Screenshot `08-picker.png`; verify search entry, category chips, and exercise list.
   - `type -Text "Squat"` → verify filtered results via `tree` → `type -Text ""` → tap an exercise card → confirm it pops back to `Live Log` and `state` shows `activeExercises` incremented by 1.
7. **Finish Workout → History Persistence**
   - On `Live Log`, `tap -Text "Finish Workout"` → verify navigation to `History` (`//history`) and `state` shows `historyCount` incremented by 1.
   - Switch to `Calendar` and verify today's date shows a workout marker and detail card.
8. **Library Filtering**
   - On `Library`, test `type -Text "..."` and category chip `tap` filtering in both `Routines` and `Exercises` modes.

## 4. Visual Inspection Checklist

When reviewing captured screenshots with `read_file`, explicitly check:
- **No missing icon glyphs:** Every icon from `FitSyntaxIcons.ttf` renders cleanly (no empty boxes/tofu).
- **Tab bar consistency:** Bottom tab bar is visible on `Start`, `Live Log`, `History`, `Library`, and **hidden** on `ExerciseFocusPage`, `ExercisePickerPage`, and `SettingsPage`.
- **No clipping or overlap:** Headers, footers, cards, badges, and buttons fit within the `412px` portrait width with clean padding.
- **Theme contrast:** Text, secondary labels, borders, selected toggles, and accent bars are legible with proper `{DynamicResource}` theme colors.

## 5. Reporting Results

Always end a smoke test run with:
1. A compact **Pass / Fail table** covering each tested screen and flow.
2. **Screenshots inspected** (stored in `$env:TEMP\fitsyntax-smoke\`, never inside the git repo).
3. Any **bugs, visual defects, or crashes** found, with exact steps to reproduce and the corresponding screenshot path.
4. Confirmation that `FitSyntax.exe` was stopped (`stop`) and any backed-up `fitsyntax-data.json` was restored if modified.
