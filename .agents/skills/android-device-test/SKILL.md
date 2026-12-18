---
name: android-device-test
description: >-
  Deploy, visually audit, debug frame-level UI flicker, and benchmark real
  cold-start and 60fps performance of FitSyntax on a connected Android phone
  (USB or Wi-Fi ADB). Use when verifying Release AOT builds, Edge-to-Edge
  insets, or real-device layout/legibility.
---

# FitSyntax Android Device Testing & Benchmarking

Test, inspect, and benchmark FitSyntax directly on a physical Android phone via ADB (USB or Wireless Debugging).

## 1. Prerequisites & Release Build

1. Build & publish the signed **Release** APK (Profiled AOT + R8):
   ```powershell
   dotnet publish src\FitSyntax.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk
   ```
   Output: `src\bin\Release\net10.0-android\publish\com.fitsyntax.app-Signed.apk`.
2. Ensure the phone is unlocked and shows as `device` (not `offline` or `unauthorized`) in `adb devices -l`.

## 2. Helper Script Commands

Use the bundled PowerShell 5.1 helper at `.agents/skills/android-device-test/scripts/android-driver.ps1` (automatically selects the first online `device` serial, ignoring stale `offline` `_adb-tls-connect` entries):

```powershell
$ad = ".agents\skills\android-device-test\scripts\android-driver.ps1"

# Check connected devices
powershell -ExecutionPolicy Bypass -File $ad devices

# Install signed Release APK (preserves app data)
powershell -ExecutionPolicy Bypass -File $ad install-release

# Safe binary PNG screenshot (avoids PowerShell 5.1 UTF-16LE corruption)
powershell -ExecutionPolicy Bypass -File $ad screenshot -OutPath "$env:TEMP\fitsyntax-android\screen.png"

# Cold-start benchmark (3 runs of force-stop + am start -W)
powershell -ExecutionPolicy Bypass -File $ad cold-start -Runs 3

# 60fps frame stats (reset first with: adb -s <serial> shell dumpsys gfxinfo com.fitsyntax.app reset)
powershell -ExecutionPolicy Bypass -File $ad gfxinfo

# Record 3s tab-switch video and extract scene-change PNG frames via ffmpeg
powershell -ExecutionPolicy Bypass -File $ad record-flicker -OutPath "$env:TEMP\fitsyntax-flicker"
```

## 3. Critical Windows PowerShell 5.1 + ADB Gotchas

- **Never use `adb exec-out screencap -p > file.png` in PowerShell 5.1:** PowerShell's `>` redirection encodes stdout as UTF-16LE and corrupts the PNG binary. Always capture to `/sdcard/*.png` and `adb pull` (handled automatically by `android-driver.ps1 screenshot`).
- **Always pass `-s <serial>` when Wi-Fi debugging is active:** Stale mDNS entries (`_adb-tls-connect._tcp offline`) cause plain `adb` commands to fail with `more than one device/emulator`.
- **Keep the phone unlocked during benchmarks:** If the screen locks, `am start -W` reports `LaunchState: UNKNOWN (0)` and `WaitTime: ~3000ms` instead of real `LaunchState: COLD` timing.
- **Measure performance on Release, not Debug:** Android Debug runs on the Mono interpreter (3–5× slower). Always benchmark cold start and `dumpsys gfxinfo` on a `Release` build (target: **50th/90th/95th ≤ 16.6ms** for 60fps).

## 4. Visual & Flicker Audit Workflow

1. Capture screenshots of every tab and sub-page (`Start` Split & Muscle, `Live Log`, `Exercise Focus`, `Exercise Picker`, `History` List & Calendar, `Library` Routines & Exercises, 3-dot Header Menu, `Settings`) and inspect each PNG with `read_file`.
2. For suspected layout jumps or transition flicker (e.g. Android 15+ Edge-to-Edge status bar inset jumps), run `record-flicker` and inspect every extracted `frame_*.png` with `read_file` to catch 1-frame glitches invisible to static screenshots.
