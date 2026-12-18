<#
.SYNOPSIS
    Builds a Release APK of FitSyntax and installs it on the connected Android device via ADB (no auto-launch).
#>

param(
    [string]$Serial
)

Set-StrictMode -Off
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$csproj = Join-Path $repoRoot "src\FitSyntax.csproj"
$publishDir = Join-Path $repoRoot "src\bin\Release\net10.0-android\publish"

# 1. Verify ADB and a connected device before building
$adb = Get-Command adb -ErrorAction SilentlyContinue
if (-not $adb) {
    $fallbackAdb = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"
    if (Test-Path $fallbackAdb) {
        $adbPath = $fallbackAdb
    } else {
        throw "adb.exe was not found in PATH or Android SDK platform-tools."
    }
} else {
    $adbPath = $adb.Source
}

$devicesOutput = & $adbPath devices
$connectedSerials = @(
    $devicesOutput |
        Select-Object -Skip 1 |
        Where-Object { $_ -match "^\S+\s+device\s*$" } |
        ForEach-Object { ($_ -split "\s+")[0] }
)

if ($connectedSerials.Count -eq 0) {
    Write-Host ($devicesOutput -join "`n") -ForegroundColor DarkGray
    throw "No authorized Android device detected. Connect your phone with USB debugging enabled and try again."
}

if ($Serial) {
    if ($connectedSerials -notcontains $Serial) {
        throw "Requested device '$Serial' is not connected. Available: $($connectedSerials -join ', ')"
    }
    $targetSerial = $Serial
} else {
    # Prefer physical USB phone over emulators / wireless entries
    $physicalUsb = @($connectedSerials | Where-Object { $_ -notlike "emulator-*" -and $_ -notlike "*:*" })
    $physicalAny = @($connectedSerials | Where-Object { $_ -notlike "emulator-*" })

    if ($physicalUsb.Count -gt 0) {
        $targetSerial = $physicalUsb[0]
    } elseif ($physicalAny.Count -gt 0) {
        $targetSerial = $physicalAny[0]
    } else {
        $targetSerial = $connectedSerials[0]
    }
}

Write-Host "Connected device(s): $($connectedSerials.Count) — targeting: $targetSerial" -ForegroundColor Cyan

# 2. Publish Release APK
Write-Host "`n[1/2] Publishing Release APK..." -ForegroundColor Cyan
& dotnet publish "$csproj" -f net10.0-android -c Release -p:AndroidPackageFormat=apk
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

# 3. Locate signed APK
$apk = Get-ChildItem -Path $publishDir -Filter "*-Signed.apk" -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $apk) {
    $apk = Get-ChildItem -Path $publishDir -Filter "*.apk" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

if (-not $apk) {
    throw "No APK found in '$publishDir'."
}

$apkSizeMb = [math]::Round($apk.Length / 1MB, 2)
Write-Host "Found APK: $($apk.Name) ($apkSizeMb MB)" -ForegroundColor Green

# 4. Install on connected device (preserve app data, no auto-launch)
Write-Host "`n[2/2] Installing APK on phone ($targetSerial)..." -ForegroundColor Cyan
& $adbPath -s $targetSerial install -r "$($apk.FullName)"
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "`nFitSyntax installed successfully!" -ForegroundColor Green
