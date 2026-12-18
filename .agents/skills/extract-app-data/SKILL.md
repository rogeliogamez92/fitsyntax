---
name: extract-app-data
description: >-
  Extract FitSyntax diagnostic logs (fitsyntax-*.log / logcat) and local JSON
  database (fitsyntax-data.json) from a connected Android phone (USB or Wi-Fi
  ADB) or the local Windows preview. Use when debugging app state, inspecting
  workout history/seed data, or pulling logs after a device test.
---

# FitSyntax Log & Database Extraction

Pull diagnostic logs and local data (`fitsyntax-data.json`) from FitSyntax on a connected Android phone via ADB (using the online-serial helper so stale mDNS entries don't break `adb`) or from the Windows preview.

## Key Paths

- **Android package:** `com.fitsyntax.app`
- **Android internal data directory (`FileSystem.AppDataDirectory`):**
  - Logs: `/data/user/0/com.fitsyntax.app/files/logs/fitsyntax-*.log`
  - Database (JSON store): `/data/user/0/com.fitsyntax.app/files/fitsyntax-data.json`
  - Cache (in-app export staging): `/data/user/0/com.fitsyntax.app/cache/`
- **In-app export filenames (Settings → Export):**
  - Logs: `fitsyntax-logs-YYYY-MM-DD-HHmm.txt`
  - Backup JSON: `fitsyntax-backup-YYYY-MM-DD.json`

## 1. Resolve the Online Android Device Serial

Always pass `-s <serial>` when Wi-Fi debugging is active:

```powershell
$adb = (Get-Command adb -ErrorAction SilentlyContinue).Source
if (-not $adb) { $adb = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe" }
$serial = (& $adb devices -l | Select-Object -Skip 1 | Where-Object { $_ -match '^\S+\s+device\b' } | Select-Object -First 1) -replace '\s+.*$', ''
if (-not $serial) { throw "No online Android device found." }
```

## 2. Extract Logs from Android

Save pulled artifacts to `$env:TEMP\fitsyntax-extract\` (avoid writing temporary dumps into the git repo).

### Option A — Internal Serilog files (Debug / debuggable builds)
```powershell
$outDir = "$env:TEMP\fitsyntax-extract\logs"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# List log files inside app storage
& $adb -s $serial shell "run-as com.fitsyntax.app ls -la files/logs"

# Pull all fitsyntax-*.log files (PowerShell 5.1 binary-safe via tar or base64/cat)
$files = & $adb -s $serial shell "run-as com.fitsyntax.app ls files/logs" | ForEach-Object { $_.Trim() } | Where-Object { $_ -like "fitsyntax-*.log" }
foreach ($f in $files) {
    $local = Join-Path $outDir $f
    & $adb -s $serial shell "run-as com.fitsyntax.app cat files/logs/$f" | Out-File -FilePath $local -Encoding utf8
}
```

### Option B — Android logcat (works on Release and Debug builds)
```powershell
$outDir = "$env:TEMP\fitsyntax-extract\logs"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$pid = (& $adb -s $serial shell pidof com.fitsyntax.app).Trim()
if ($pid) {
    & $adb -s $serial logcat -d --pid=$pid | Out-File -FilePath (Join-Path $outDir "logcat-fitsyntax.txt") -Encoding utf8
} else {
    & $adb -s $serial logcat -d -t 500 | Out-File -FilePath (Join-Path $outDir "logcat-recent.txt") -Encoding utf8
}
```

### Option C — Release build fallback (non-rooted)
If `run-as` prints `package not debuggable: com.fitsyntax.app`, either:
- Use **Settings → Export Logs** in the app and save the `.txt` file to Downloads, then pull it:
  `& $adb -s $serial pull /sdcard/Download/<file> $outDir`
- Or rely on Option B (`logcat`) for live runtime diagnostics.

## 3. Extract Database (`fitsyntax-data.json`) from Android

### Option A — Internal JSON store (Debug / debuggable builds)
```powershell
$outDir = "$env:TEMP\fitsyntax-extract\db"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$localDb = Join-Path $outDir "fitsyntax-data.json"
& $adb -s $serial shell "run-as com.fitsyntax.app cat files/fitsyntax-data.json" | Out-File -FilePath $localDb -Encoding utf8
```

### Option B — Release build fallback (non-rooted)
If `run-as` prints `package not debuggable: com.fitsyntax.app`:
- Open **Settings → Export Backup** in FitSyntax and save `fitsyntax-backup-*.json` to Downloads (or Google Drive).
- Pull from Downloads if saved locally:
  ```powershell
  & $adb -s $serial shell "ls -t /sdcard/Download/fitsyntax-backup-*.json 2>/dev/null"
  & $adb -s $serial pull /sdcard/Download/<file> $outDir
  ```

## 4. Windows PowerShell 5.1 Gotchas

- Never use `adb exec-out` with `>` redirection for binary files (PowerShell 5.1 re-encodes stdout as UTF-16LE).
- For text logs/JSON, pipe to `Out-File -Encoding utf8`.
- Never commit extracted logs or personal backup JSON files into the repository.
