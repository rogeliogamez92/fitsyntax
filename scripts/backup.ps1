<#
.SYNOPSIS
    Backs up the fitsyntax workspace (using git archive if a git repo, otherwise 7-Zip directly),
    optionally encrypts it with AES-256 via 7-Zip, moves it to Google Drive ("G:\My Drive\code\fitsyntax"),
    and retains only the 10 most recent backups.

.DESCRIPTION
    1. Packages project files (via `git archive` if .git exists, otherwise directly via 7-Zip excluding
       build output folders like `bin` and `obj`).
    2. Uses 7-Zip to produce a .zip archive (encrypted with AES-256 if -Password or $env:FITSYNTAX_BACKUP_PASSWORD is set).
    3. Moves the archive into Google Drive (atomic move avoids partial sync locks).
    4. Automatically purges older backups if the count exceeds MaxBackups (default: 10).

.PARAMETER Destination
    Target folder where the zip archive will be saved.
    Default: "G:\My Drive\code\fitsyntax"

.PARAMETER MaxBackups
    Maximum number of recent backups to keep in the destination folder.
    Default: 10

.PARAMETER Password
    Optional AES-256 encryption password for the zip archive (SecureString).
    Can also be supplied via $env:FITSYNTAX_BACKUP_PASSWORD.

.PARAMETER Ref
    Git reference/branch/commit to archive (only used when .git is present).
    Default: "HEAD"

.PARAMETER RepoRoot
    Root directory of the workspace.
    Default: Automatically resolved to the parent directory of this script.

.EXAMPLE
    .\scripts\backup.ps1
    Creates a backup in "G:\My Drive\code\fitsyntax" and retains the 10 newest backups.

.EXAMPLE
    .\scripts\backup.ps1 -MaxBackups 5
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Destination = "G:\My Drive\code\fitsyntax",

    [Parameter(Mandatory = $false)]
    [int]$MaxBackups = 10,

    [Parameter(Mandatory = $false)]
    [System.Security.SecureString]$Password,

    [Parameter(Mandatory = $false)]
    [string]$Ref = "HEAD",

    [Parameter(Mandatory = $false)]
    [string]$RepoRoot
)

function ConvertTo-PlainText {
    param(
        [Parameter(Mandatory = $true)]
        [System.Security.SecureString]$SecureString
    )

    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureString)
    try {
        return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

if (-not $Password -and $env:FITSYNTAX_BACKUP_PASSWORD) {
    $Password = ConvertTo-SecureString -String $env:FITSYNTAX_BACKUP_PASSWORD -AsPlainText -Force
}

Set-StrictMode -Off
$ErrorActionPreference = "Stop"

# 1. Resolve Workspace / Repository Root
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $scriptDir = $PSScriptRoot
    if (Test-Path (Join-Path $scriptDir "..\src\FitSyntax.csproj")) {
        $RepoRoot = (Resolve-Path (Join-Path $scriptDir "..")).Path
    } elseif (Test-Path (Join-Path $scriptDir "src\FitSyntax.csproj")) {
        $RepoRoot = (Resolve-Path $scriptDir).Path
    } else {
        $RepoRoot = (Get-Location).Path
    }
}

$isGitRepo = Test-Path (Join-Path $RepoRoot ".git")
$hasPassword = $null -ne $Password

Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "     FitSyntax Workspace Backup Utility   " -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "Workspace  : $RepoRoot"
Write-Host "Mode       : $(if ($isGitRepo) { "Git archive ($Ref)" } else { 'Direct folder archive' })"
Write-Host "Destination: $Destination"
Write-Host "Retention  : Keep newest $MaxBackups backup(s)"
Write-Host "Encryption : $(if ($hasPassword) { 'AES-256 (Password: ***)' } else { 'None' })"
Write-Host ""

# 2. Validate prerequisites
if ($isGitRepo) {
    $gitCmd = Get-Command git -ErrorAction SilentlyContinue
    if (-not $gitCmd) {
        throw "git executable was not found in PATH."
    }
}

$sevenZipCandidatePaths = @(
    "C:\Program Files\7-Zip\7z.exe",
    "C:\Program Files (x86)\7-Zip\7z.exe"
)
$sevenZipFromPath = Get-Command 7z -ErrorAction SilentlyContinue
if ($sevenZipFromPath -and $sevenZipFromPath.Source) {
    $sevenZipCandidatePaths += $sevenZipFromPath.Source
}

$sevenZipPath = $null
foreach ($candidate in $sevenZipCandidatePaths) {
    if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -Path $candidate -PathType Leaf)) {
        $sevenZipPath = $candidate
        break
    }
}

if (-not $sevenZipPath) {
    throw "7-Zip (7z.exe) was not found. Please install 7-Zip to create backup archives."
}
Write-Host "Found 7-Zip at: $sevenZipPath" -ForegroundColor DarkGray

# Check destination drive accessibility
$destDrive = Split-Path -Qualifier $Destination
if (-not [string]::IsNullOrWhiteSpace($destDrive) -and -not (Test-Path $destDrive)) {
    throw "Destination drive '$destDrive' is not mounted or accessible. Please ensure Google Drive is running."
}

# Ensure destination folder exists
if (-not (Test-Path -Path $Destination)) {
    Write-Host "Destination directory does not exist. Creating '$Destination'..." -ForegroundColor Yellow
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
}

# 3. Determine Backup Filename
# Format: fitsyntax_yyyyMMdd.zip (or fitsyntax_yyyyMMdd_HHmmss.zip if a file for today already exists)
$dateStr = Get-Date -Format "yyyyMMdd"
$targetFileName = "fitsyntax_${dateStr}.zip"
$destPath = Join-Path $Destination $targetFileName

if (Test-Path -Path $destPath) {
    $timeStr = Get-Date -Format "HHmmss"
    $targetFileName = "fitsyntax_${dateStr}_${timeStr}.zip"
    $destPath = Join-Path $Destination $targetFileName
}

Write-Host "Target backup file: $targetFileName" -ForegroundColor Green

# 4. Create Temporary Working Files
$uniqueId = [Guid]::NewGuid().ToString("N")
$tempTar = Join-Path ([System.IO.Path]::GetTempPath()) "fitsyntax_backup_${uniqueId}.tar"
$tempExtractDir = Join-Path ([System.IO.Path]::GetTempPath()) "fitsyntax_stage_${uniqueId}"
$tempZip = Join-Path ([System.IO.Path]::GetTempPath()) $targetFileName

try {
    $plainPassword = $null
    if ($hasPassword) {
        $plainPassword = ConvertTo-PlainText -SecureString $Password
    }

    if ($isGitRepo) {
        # Step A: Export tracked git files using git archive
        Write-Host "`n[1/4] Exporting repository using 'git archive' ($Ref)..." -ForegroundColor Cyan
        & git -C "$RepoRoot" archive --format=tar "$Ref" -o "$tempTar"
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tempTar)) {
            throw "git archive failed to create the tar package."
        }

        # Step B: Extract tar to temporary staging directory
        Write-Host "[2/4] Unpacking to temporary staging area..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $tempExtractDir -Force | Out-Null
        & tar -xf "$tempTar" -C "$tempExtractDir"
        if ($LASTEXITCODE -ne 0) {
            throw "tar extraction failed to unpack the staging files."
        }

        # Step C: Compress (and optionally encrypt) into ZIP using 7-Zip
        Write-Host "[3/4] Compressing archive via 7-Zip..." -ForegroundColor Cyan
        Push-Location "$tempExtractDir"
        try {
            if ([string]::IsNullOrEmpty($plainPassword)) {
                & "$sevenZipPath" a -tzip -r "$tempZip" * | Out-Null
            } else {
                & "$sevenZipPath" a -tzip -p"$plainPassword" -mem=AES256 -r "$tempZip" * | Out-Null
            }
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tempZip)) {
                throw "7-Zip failed to generate the archive."
            }
        } finally {
            $plainPassword = $null
            Pop-Location
        }
    } else {
        # Direct 7-Zip archive excluding build outputs and git metadata
        Write-Host "`n[1/2] Compressing workspace via 7-Zip..." -ForegroundColor Cyan
        $excludes = @(
            "-xr!.git",
            "-xr!bin",
            "-xr!obj"
        )
        Push-Location "$RepoRoot"
        try {
            if ([string]::IsNullOrEmpty($plainPassword)) {
                & "$sevenZipPath" a -tzip -r @excludes "$tempZip" * | Out-Null
            } else {
                & "$sevenZipPath" a -tzip -p"$plainPassword" -mem=AES256 -r @excludes "$tempZip" * | Out-Null
            }
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tempZip)) {
                throw "7-Zip failed to generate the archive."
            }
        } finally {
            $plainPassword = $null
            Pop-Location
        }
    }

    $zipFileSize = (Get-Item $tempZip).Length
    $zipFileSizeMb = [math]::Round($zipFileSize / 1MB, 2)
    Write-Host "Archive generated successfully ($zipFileSizeMb MB)." -ForegroundColor Green

    # Move to Google Drive destination
    $moveStep = if ($isGitRepo) { "[4/4]" } else { "[2/2]" }
    Write-Host "$moveStep Moving archive to '$destPath'..." -ForegroundColor Cyan
    Move-Item -Path "$tempZip" -Destination "$destPath" -Force
    Write-Host "Backup successfully placed in Google Drive!" -ForegroundColor Green

    # 5. Enforce Retention Policy (Keep only MaxBackups)
    Write-Host "`nChecking retention policy (keeping newest $MaxBackups)..." -ForegroundColor Cyan
    $allBackups = Get-ChildItem -Path $Destination -File -Filter "fitsyntax_*.zip" |
        Sort-Object -Property @{ Expression = { $_.Name } }, LastWriteTime -Descending

    if ($allBackups.Count -gt $MaxBackups) {
        $toRemove = $allBackups | Select-Object -Skip $MaxBackups
        Write-Host "Found $($allBackups.Count) total backups. Pruning $($toRemove.Count) older backup(s):" -ForegroundColor Yellow
        foreach ($oldFile in $toRemove) {
            $oldSizeMb = [math]::Round($oldFile.Length / 1MB, 2)
            Write-Host "  - Deleting: $($oldFile.Name) ($oldSizeMb MB)" -ForegroundColor DarkGray
            Remove-Item -Path $oldFile.FullName -Force
        }
        Write-Host "Retention cleanup completed. Exactly $MaxBackups backups remain." -ForegroundColor Green
    } else {
        Write-Host "Retention count ($($allBackups.Count)) is within the limit of $MaxBackups. No pruning needed." -ForegroundColor Green
    }

    Write-Host "`nBackup completed successfully!" -ForegroundColor Green
    Write-Host "File: $destPath" -ForegroundColor Cyan

} finally {
    # Always clean up temporary resources
    if (Test-Path $tempTar) {
        Remove-Item -Path $tempTar -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $tempExtractDir) {
        Remove-Item -Path $tempExtractDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $tempZip) {
        Remove-Item -Path $tempZip -Force -ErrorAction SilentlyContinue
    }
}
