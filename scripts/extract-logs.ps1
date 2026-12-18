<#
.SYNOPSIS
    Extracts FitSyntax diagnostic logs from the connected Android phone via ADB.
.DESCRIPTION
    Tries internal Serilog files (fitsyntax-*.log) via `run-as` on debuggable builds.
    On Release (non-debuggable) builds without root, pulls Android logcat for the app
    and checks /sdcard/Download/ for any in-app exported fitsyntax-logs-*.txt files.
#>
[CmdletBinding()]
param(
    [string]$Serial = "",
    [string]$OutDir = (Join-Path $env:TEMP "fitsyntax-extract\logs"),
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

$extractedAny = $false

# 3. Try internal Serilog files via run-as (Debug builds)
$lsOut = (& $adb -s $dev shell "run-as $Package ls files/logs 2>&1") -join "`n"
if ($lsOut -notmatch "not debuggable|Permission denied|No such file") {
    $files = $lsOut -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -like "fitsyntax-*.log" }
    foreach ($f in $files) {
        $local = Join-Path $OutDir $f
        & $adb -s $dev shell "run-as $Package cat files/logs/$f" | Out-File -FilePath $local -Encoding utf8
        $size = (Get-Item $local).Length
        Write-Host "Pulled Serilog: $local ($size bytes)" -ForegroundColor Green
        $extractedAny = $true
    }
} else {
    Write-Host "Note: run-as unavailable (likely a signed Release build). Falling back to logcat + Downloads." -ForegroundColor Yellow
}

# 4. Pull any in-app exported logs from /sdcard/Download/
$dlLogs = (& $adb -s $dev shell "ls -t /sdcard/Download/fitsyntax-logs-*.txt 2>/dev/null") -join "`n"
$dlFiles = $dlLogs -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -like "/sdcard/Download/*" }
foreach ($remote in $dlFiles) {
    $name = [System.IO.Path]::GetFileName($remote)
    $local = Join-Path $OutDir $name
    & $adb -s $dev pull $remote $local | Out-Null
    Write-Host "Pulled export: $local" -ForegroundColor Green
    $extractedAny = $true
}

# 5. Capture live logcat
$appPid = (& $adb -s $dev shell "pidof $Package 2>/dev/null").Trim()
if ($appPid) {
    $logcatPath = Join-Path $OutDir "logcat-$Package.txt"
    & $adb -s $dev logcat -d --pid=$appPid | Out-File -FilePath $logcatPath -Encoding utf8
    $size = (Get-Item $logcatPath).Length
    Write-Host "Saved logcat (PID $appPid): $logcatPath ($size bytes)" -ForegroundColor Green
    $extractedAny = $true
} else {
    $logcatPath = Join-Path $OutDir "logcat-recent.txt"
    & $adb -s $dev logcat -d -t 500 | Out-File -FilePath $logcatPath -Encoding utf8
    Write-Host "App is not running; saved recent logcat (500 lines): $logcatPath" -ForegroundColor Yellow
    $extractedAny = $true
}

if (-not $extractedAny) {
    Write-Host "No logs found. On Release builds, use Settings -> Export Logs in FitSyntax." -ForegroundColor Yellow
} else {
    Write-Host "`nDone! Opening output folder..." -ForegroundColor Green
    Start-Process explorer.exe $OutDir
}
