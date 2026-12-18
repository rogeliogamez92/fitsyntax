<#
.SYNOPSIS
    Extracts FitSyntax's local JSON database (fitsyntax-data.json) from the connected Android phone via ADB.
.DESCRIPTION
    Tries internal app storage via `run-as` on debuggable builds.
    On Release (non-debuggable) builds without root, checks /sdcard/Download/ for any
    in-app exported fitsyntax-backup-*.json files.
#>
[CmdletBinding()]
param(
    [string]$Serial = "",
    [string]$OutDir = (Join-Path $env:TEMP "fitsyntax-extract\db"),
    [string]$Package = "com.fitsyntax.app"
)

Set-StrictMode -Off
$ErrorActionPreference = "Stop"

# 1. Resolve adb
$adbCmd = Get-Command adb -ErrorAction SilentlyContinue
if ($adbCmd) {
    $adb = $adbCmd.Source
} else {
    $fallback = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"
    if (Test-Path $fallback) {
        $adb = $fallback
    } else {
        throw "adb.exe not found in PATH or Android SDK platform-tools."
    }
}

# 2. Resolve online device serial
$lines = & $adb devices -l
$online = @($lines | Select-Object -Skip 1 | Where-Object { $_ -match '^\S+\s+device\b' } | ForEach-Object { ($_ -split '\s+')[0] })
if ($online.Count -eq 0) {
    throw "No online Android device found. Check USB/Wi-Fi debugging."
}
if ($Serial) {
    if ($online -notcontains $Serial) {
        throw "Device '$Serial' not online. Available: $($online -join ', ')"
    }
    $dev = $Serial
} else {
    $usb = @($online | Where-Object { $_ -notlike "emulator-*" -and $_ -notlike "*:*" })
    $dev = if ($usb.Count -gt 0) { $usb[0] } else { $online[0] }
}

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
}

Write-Host "Device: $dev" -ForegroundColor Cyan
Write-Host "Output: $OutDir" -ForegroundColor Cyan

$extractedPath = $null

# 3. Try internal fitsyntax-data.json via run-as (Debug builds)
$probe = (& $adb -s $dev shell "run-as $Package ls files/fitsyntax-data.json 2>&1") -join "`n"
if ($probe -notmatch "not debuggable|Permission denied|No such file") {
    $localDb = Join-Path $OutDir "fitsyntax-data.json"
    & $adb -s $dev shell "run-as $Package cat files/fitsyntax-data.json" | Out-File -FilePath $localDb -Encoding utf8
    $size = (Get-Item $localDb).Length
    Write-Host "Pulled DB: $localDb ($size bytes)" -ForegroundColor Green
    $extractedPath = $localDb
} else {
    Write-Host "Note: run-as unavailable (likely a signed Release build). Checking /sdcard/Download/ for backups..." -ForegroundColor Yellow
}

# 4. Pull latest backup from /sdcard/Download/ if not already extracted
if (-not $extractedPath) {
    $dlOut = (& $adb -s $dev shell "ls -t /sdcard/Download/fitsyntax-backup-*.json 2>/dev/null") -join "`n"
    $latest = $dlOut -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -like "/sdcard/Download/*" } | Select-Object -First 1
    if ($latest) {
        $name = [System.IO.Path]::GetFileName($latest)
        $localDb = Join-Path $OutDir $name
        & $adb -s $dev pull $latest $localDb | Out-Null
        $size = (Get-Item $localDb).Length
        Write-Host "Pulled backup: $localDb ($size bytes)" -ForegroundColor Green
        $extractedPath = $localDb
    }
}

if (-not $extractedPath) {
    Write-Host "`nNo database file accessible via ADB on this Release build." -ForegroundColor Yellow
    Write-Host "To extract it: open FitSyntax -> Settings -> Export Backup -> save to Downloads, then re-run this script." -ForegroundColor Yellow
    exit 1
}

# 5. Print quick JSON summary
try {
    $json = Get-Content -Path $extractedPath -Raw -Encoding utf8 | ConvertFrom-Json
    $historyCount = if ($json.HistoryItems) { $json.HistoryItems.Count } else { 0 }
    $routineCount = if ($json.LibraryRoutines) { $json.LibraryRoutines.Count } else { 0 }
    $exerciseCount = if ($json.LibraryExercises) { $json.LibraryExercises.Count } else { 0 }
    Write-Host "`nSummary:" -ForegroundColor Cyan
    Write-Host "  SchemaVersion   : $($json.SchemaVersion)"
    Write-Host "  ExportedAtUtc   : $($json.ExportedAtUtc)"
    Write-Host "  HistoryItems    : $historyCount"
    Write-Host "  LibraryRoutines : $routineCount"
    Write-Host "  LibraryExercises: $exerciseCount"
} catch {
    Write-Host "Could not parse JSON summary: $_" -ForegroundColor Yellow
}

Write-Host "`nDone! Opening output folder..." -ForegroundColor Green
Start-Process explorer.exe $OutDir
