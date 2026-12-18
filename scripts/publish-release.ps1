<#
.SYNOPSIS
  Safely build, verify, tag, and publish a public FitSyntax Android Release APK.

.DESCRIPTION
  Enforces that src\Resources\Seed\fitnotes_seed.csv contains no personal workout
  history rows, verifies Android + Windows Debug builds, publishes the signed
  Android Release APK (Profiled AOT + R8) locally (never deploys to a phone),
  pushes the annotated v<Version> tag, and publishes to GitHub Releases via `gh`
  if installed and authenticated.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+(\.\d+)?(-[a-zA-Z0-9.-]+)?$')]
    [string]$Version,

    [string]$Title,
    [string]$NotesFile,
    [switch]$SkipBuilds,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    if (-not $Title) {
        $Title = "FitSyntax v$Version"
    }
    $tag = "v$Version"
    $csproj = Join-Path $repoRoot "src\FitSyntax.csproj"
    $seedCsv = Join-Path $repoRoot "src\Resources\Seed\fitnotes_seed.csv"
    $publishedApk = Join-Path $repoRoot "src\bin\Release\net10.0-android\publish\com.fitsyntax.app-Signed.apk"
    $stageDir = Join-Path $env:TEMP "fitsyntax-release"
    $stagedApk = Join-Path $stageDir "FitSyntax-$tag.apk"

    Write-Host "==> Checking seed CSV for personal workout history..." -ForegroundColor Cyan
    if (Test-Path $seedCsv) {
        $dataRows = @(Get-Content $seedCsv | Select-Object -Skip 1 | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
        if ($dataRows.Count -gt 0) {
            throw "ABORTED: $seedCsv contains $($dataRows.Count) workout row(s). Remove personal history rows before publishing a public release."
        }
    }
    Write-Host "    OK: no personal history rows in fitnotes_seed.csv." -ForegroundColor Green

    if ($DryRun) {
        Write-Host "==> DryRun complete. Would build/publish $tag -> $stagedApk and push tag to origin." -ForegroundColor Yellow
        return
    }

    if (-not $SkipBuilds) {
        Write-Host "==> Verifying Android Debug build..." -ForegroundColor Cyan
        dotnet build $csproj -c Debug -f net10.0-android --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Android Debug build failed ($LASTEXITCODE)." }

        Write-Host "==> Verifying Windows preview Debug build..." -ForegroundColor Cyan
        dotnet build $csproj -c Debug -f net10.0-windows10.0.19041.0 --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Windows Debug build failed ($LASTEXITCODE)." }

        Write-Host "==> Publishing signed Android Release APK (Profiled AOT + R8)..." -ForegroundColor Cyan
        dotnet publish $csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Android Release publish failed ($LASTEXITCODE)." }
    }

    if (-not (Test-Path $publishedApk)) {
        throw "Signed Release APK not found at: $publishedApk"
    }

    New-Item -ItemType Directory -Force -Path $stageDir | Out-Null
    Copy-Item -Force -Path $publishedApk -Destination $stagedApk
    $apkSizeMb = [Math]::Round((Get-Item $stagedApk).Length / 1MB, 2)
    Write-Host "==> Staged APK: $stagedApk ($apkSizeMb MB)" -ForegroundColor Green

    Write-Host "==> Tagging and pushing $tag..." -ForegroundColor Cyan
    $existingTag = git tag -l $tag
    if ($existingTag) {
        git tag -fa $tag -m $Title
    } else {
        git tag -a $tag -m $Title
    }
    if ($LASTEXITCODE -ne 0) { throw "git tag failed ($LASTEXITCODE)." }

    git push origin $tag --force
    if ($LASTEXITCODE -ne 0) { throw "git push tag failed ($LASTEXITCODE)." }

    $ghCmd = Get-Command gh -ErrorAction SilentlyContinue
    if ($ghCmd) {
        Write-Host "==> Publishing GitHub Release via gh CLI..." -ForegroundColor Cyan
        $ghArgs = @("release", "create", $tag, $stagedApk, "--title", $Title)
        if ($NotesFile) {
            $ghArgs += @("--notes-file", $NotesFile)
        } else {
            $ghArgs += @("--generate-notes")
        }
        & $ghCmd.Source @ghArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed ($LASTEXITCODE)." }
        Write-Host "==> Release $tag published successfully!" -ForegroundColor Green
    } else {
        $remoteUrl = (git remote get-url origin) -replace '\.git$', ''
        Write-Host ""
        Write-Host "NOTE: 'gh' CLI is not installed, so the tag was pushed but the GitHub Release entry was not created automatically." -ForegroundColor Yellow
        Write-Host "Staged APK ready to attach: $stagedApk"
        Write-Host "Create release manually: $remoteUrl/releases/new?tag=$tag"
        Write-Host "Or install gh once: winget install --id GitHub.cli && gh auth login"
    }
}
finally {
    Pop-Location
}
