<#
.SYNOPSIS
    ADB helper for testing, capturing screenshots, debugging flicker, and benchmarking FitSyntax on a real Android phone.
.DESCRIPTION
    Compatible with Windows PowerShell 5.1+. Automatically selects the first online ADB
    device (ignoring stale offline mDNS entries) and avoids PowerShell 5.1 UTF-16LE
    binary corruption when pulling PNG screenshots.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet("devices", "install-release", "screenshot", "cold-start", "gfxinfo", "record-flicker")]
    [string]$Action,

    [string]$Serial = "",
    [string]$OutPath = "",
    [string]$Package = "com.fitsyntax.app",
    [int]$Runs = 3,
    [int]$Seconds = 3
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Resolve-Adb {
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"
    if (Test-Path $fallback) { return $fallback }
    throw "adb.exe not found in PATH or Android SDK platform-tools."
}

$adb = Resolve-Adb

function Resolve-OnlineSerial {
    if (-not [string]::IsNullOrWhiteSpace($Serial)) { return $Serial }
    $lines = & $adb devices -l
    $online = @(
        $lines | Select-Object -Skip 1 | Where-Object { $_ -match '^\S+\s+device\b' }
    )
    if ($online.Count -eq 0) {
        throw "No online Android device found. Check USB/Wi-Fi debugging and run 'adb devices -l'."
    }
    return ($online[0] -split '\s+')[0]
}

function Resolve-LauncherActivity($devSerial) {
    $resolved = (& $adb -s $devSerial shell cmd package resolve-activity --brief $Package | Select-Object -Last 1).Trim()
    if ([string]::IsNullOrWhiteSpace($resolved) -or $resolved -notmatch '/') {
        throw "Could not resolve launcher activity for package '$Package' (got '$resolved')."
    }
    return $resolved
}

switch ($Action) {
    "devices" {
        & $adb devices -l
    }

    "install-release" {
        $dev = Resolve-OnlineSerial
        $apk = Get-ChildItem "src\bin\Release\net10.0-android\publish\*-Signed.apk" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $apk) {
            throw "No signed Release APK found. Run: dotnet publish src\FitSyntax.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk"
        }
        Write-Output ("Installing {0} ({1} MB) on {2}..." -f $apk.Name, [math]::Round($apk.Length / 1MB, 2), $dev)
        & $adb -s $dev install -r $apk.FullName
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    "screenshot" {
        if ([string]::IsNullOrWhiteSpace($OutPath)) {
            throw "Specify -OutPath for screenshot."
        }
        $dev = Resolve-OnlineSerial
        $outDir = Split-Path $OutPath -Parent
        if ($outDir -and -not (Test-Path $outDir)) {
            New-Item -ItemType Directory -Path $outDir -Force | Out-Null
        }
        $remote = "/sdcard/fitsyntax_snap_$([guid]::NewGuid().ToString('N').Substring(0,8)).png"
        & $adb -s $dev shell screencap -p $remote
        & $adb -s $dev pull $remote $OutPath | Out-Null
        & $adb -s $dev shell rm $remote
        Write-Output ("SAVED {0}" -f (Resolve-Path $OutPath).Path)
    }

    "cold-start" {
        $dev = Resolve-OnlineSerial
        $act = Resolve-LauncherActivity $dev
        Write-Output "Device=$dev Activity=$act"
        for ($i = 1; $i -le $Runs; $i++) {
            & $adb -s $dev shell am force-stop $Package
            Start-Sleep -Milliseconds 600
            Write-Output "=== COLD START RUN $i ==="
            & $adb -s $dev shell am start -W -n $act
            Start-Sleep -Milliseconds 1000
        }
    }

    "gfxinfo" {
        $dev = Resolve-OnlineSerial
        & $adb -s $dev shell dumpsys gfxinfo $Package |
            Select-String -Pattern "Total frames|Janky frames|50th|90th|95th|99th|Number Missed"
    }

    "record-flicker" {
        if ([string]::IsNullOrWhiteSpace($OutPath)) {
            throw "Specify -OutPath (directory) for record-flicker frames."
        }
        $ff = Get-Command ffmpeg -ErrorAction SilentlyContinue
        if (-not $ff) {
            throw "ffmpeg is required in PATH for record-flicker frame extraction."
        }
        $dev = Resolve-OnlineSerial
        $act = Resolve-LauncherActivity $dev
        if (Test-Path $OutPath) { Remove-Item $OutPath -Recurse -Force }
        New-Item -ItemType Directory -Path $OutPath -Force | Out-Null

        & $adb -s $dev shell am start -W -n $act | Out-Null
        Start-Sleep -Milliseconds 500
        $remote = "/sdcard/fitsyntax_flicker.mp4"
        $localMp4 = Join-Path $OutPath "capture.mp4"

        $rec = Start-Process -FilePath $adb -ArgumentList "-s $dev shell screenrecord --time-limit $Seconds $remote" -PassThru -NoNewWindow
        Start-Sleep -Milliseconds 300
        # Tap across Live Log, History, Library (1080x2340 coordinates)
        & $adb -s $dev shell input tap 405 2120; Start-Sleep -Milliseconds 650
        & $adb -s $dev shell input tap 675 2120; Start-Sleep -Milliseconds 650
        & $adb -s $dev shell input tap 945 2120
        $rec.WaitForExit()

        & $adb -s $dev pull $remote $localMp4 | Out-Null
        & $adb -s $dev shell rm $remote
        & ffmpeg -loglevel error -i $localMp4 -vf "select='gt(scene,0.005)'" -fps_mode vfr (Join-Path $OutPath "frame_%03d.png")
        Get-ChildItem $OutPath -Filter "frame_*.png" | Select-Object Name, Length
    }
}
