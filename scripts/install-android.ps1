<#
.SYNOPSIS
    Builds a Release APK of FitSyntax and installs it on the connected Android device via ADB (no auto-launch).
#>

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
$connectedDevices = @(
    $devicesOutput |
        Select-Object -Skip 1 |
        Where-Object { $_ -match "^\S+\s+device\s*$" }
)

if ($connectedDevices.Count -eq 0) {
    Write-Host ($devicesOutput -join "`n") -ForegroundColor DarkGray
    throw "No authorized Android device detected. Connect your phone with USB debugging enabled and try again."
}

Write-Host "Connected device(s): $($connectedDevices.Count)" -ForegroundColor Cyan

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
Write-Host "`n[2/2] Installing APK on phone..." -ForegroundColor Cyan
& $adbPath install -r "$($apk.FullName)"
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "`nFitSyntax installed successfully!" -ForegroundColor Green
