<#
.SYNOPSIS
  Populate, inspect, or clear FitSyntax's embedded FitNotes seed CSV.

.DESCRIPTION
  Manages src\Resources\Seed\fitnotes_seed.csv for local personal builds while
  keeping public commits and GitHub releases free of personal workout history.

  - Default mode: filters a FitNotes CSV export from -Since onward (yyyy-MM-dd),
    writes UTF-8 without BOM to src\Resources\Seed\fitnotes_seed.csv, prints a
    summary, and flags any exercises/categories missing from FitNotesSeedLoader.cs.
  - -Clear: resets fitnotes_seed.csv back to the header-only template so it is
    safe to commit and passes scripts\publish-release.ps1.
  - -Status: prints whether fitnotes_seed.csv is clean (header-only) or seeded.
#>
[CmdletBinding()]
param(
    [string]$CsvPath = (Join-Path $env:USERPROFILE "Downloads\FitNotes_Export.csv"),

    [ValidatePattern('^\d{4}-\d{2}-\d{2}$')]
    [string]$Since = "2026-07-01",

    [switch]$Clear,
    [switch]$Status
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$seedCsv = Join-Path $repoRoot "src\Resources\Seed\fitnotes_seed.csv"
$loaderCs = Join-Path $repoRoot "src\Services\FitNotesSeedLoader.cs"
$defaultHeader = "Date,Exercise,Category,Weight,Weight Unit,Reps,Distance,Distance Unit,Time"
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Write-SeedFile {
    param(
        [string]$Path,
        [string[]]$Lines
    )
    $dir = Split-Path -Parent $Path
    if (-not (Test-Path $dir)) {
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
    }
    $content = ($Lines -join "`n") + "`n"
    [System.IO.File]::WriteAllText($Path, $content, $utf8NoBom)
}

function Show-SeedSummary {
    param([string]$Path)
    if (-not (Test-Path $Path)) {
        Write-Host "Seed file not found: $Path" -ForegroundColor Yellow
        return
    }

    $rows = @(Import-Csv -Path $Path | Where-Object { -not [string]::IsNullOrWhiteSpace($_.Date) })
    if ($rows.Count -eq 0) {
        Write-Host "Status: CLEAN (header-only, 0 workout rows) — safe for git commit and publish-release.ps1." -ForegroundColor Green
        return
    }

    $dates = @($rows | Select-Object -ExpandProperty Date | Sort-Object -Unique)
    $exercises = @($rows | Select-Object -ExpandProperty Exercise | Sort-Object -Unique)
    $categories = @($rows | Group-Object Category | Sort-Object Name | ForEach-Object { "$($_.Name): $($_.Count)" })
    $units = @($rows | Select-Object -ExpandProperty 'Weight Unit' | Where-Object { $_ } | Sort-Object -Unique)

    Write-Host "Status: SEEDED ($($rows.Count) workout rows)" -ForegroundColor Cyan
    Write-Host "  Date range : $($dates[0]) to $($dates[-1]) ($($dates.Count) workout days)"
    Write-Host "  Exercises  : $($exercises.Count) unique"
    Write-Host "  Categories : $($categories -join ', ')"
    if ($units.Count -gt 0) {
        Write-Host "  Units      : $($units -join ', ')"
    }
}

function Check-LoaderMappings {
    param(
        [string]$LoaderPath,
        [object[]]$Rows
    )
    if (-not (Test-Path $LoaderPath) -or $Rows.Count -eq 0) {
        return
    }

    $loaderText = Get-Content -Path $LoaderPath -Raw
    $mappedIcons = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($m in [regex]::Matches($loaderText, '\["([^"]+)"\]\s*=\s*Icons\.')) {
        [void]$mappedIcons.Add($m.Groups[1].Value)
    }

    $mappedCategories = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($m in [regex]::Matches($loaderText, '\["([^"]+)"\]\s*=\s*"#[0-9A-Fa-f]{6}"')) {
        [void]$mappedCategories.Add($m.Groups[1].Value)
    }

    $unmappedExercises = @(
        $Rows | Select-Object -ExpandProperty Exercise -Unique |
            Where-Object { $_ -and -not $mappedIcons.Contains($_.Trim()) } |
            Sort-Object
    )
    $unmappedCategories = @(
        $Rows | Select-Object -ExpandProperty Category -Unique |
            Where-Object { $_ -and -not $mappedCategories.Contains($_.Trim()) } |
            Sort-Object
    )

    if ($unmappedExercises.Count -gt 0) {
        Write-Host ""
        Write-Host "WARNING: $($unmappedExercises.Count) exercise(s) not mapped in FitNotesSeedLoader.ExerciseIcons (will use fallback icon):" -ForegroundColor Yellow
        foreach ($ex in $unmappedExercises) {
            Write-Host "  - $ex" -ForegroundColor Yellow
        }
    }

    if ($unmappedCategories.Count -gt 0) {
        Write-Host ""
        Write-Host "WARNING: $($unmappedCategories.Count) category(ies) not mapped in FitNotesSeedLoader.CategoryAccents (will use fallback accent):" -ForegroundColor Yellow
        foreach ($cat in $unmappedCategories) {
            Write-Host "  - $cat" -ForegroundColor Yellow
        }
    }
}

if ($Status) {
    Show-SeedSummary -Path $seedCsv
    return
}

if ($Clear) {
    Write-SeedFile -Path $seedCsv -Lines @($defaultHeader)
    Write-Host "==> Cleared $seedCsv to header-only." -ForegroundColor Green
    Write-Host "    Safe to commit and run scripts\publish-release.ps1." -ForegroundColor Green
    return
}

if (-not (Test-Path $CsvPath)) {
    throw "FitNotes CSV not found at: $CsvPath"
}

Write-Host "==> Reading $CsvPath (filtering Date >= $Since)..." -ForegroundColor Cyan

$rawLines = [System.IO.File]::ReadAllLines($CsvPath)
if ($rawLines.Length -eq 0) {
    throw "Input CSV is empty: $CsvPath"
}

$header = $rawLines[0].TrimStart([char]0xFEFF)
$filteredLines = [System.Collections.Generic.List[string]]::new()
$filteredLines.Add($header)

for ($i = 1; $i -lt $rawLines.Length; $i++) {
    $line = $rawLines[$i]
    if ([string]::IsNullOrWhiteSpace($line)) {
        continue
    }

    $commaIdx = $line.IndexOf(',')
    if ($commaIdx -le 0) {
        continue
    }

    $dateToken = $line.Substring(0, $commaIdx).Trim().Trim('"')
    if ($dateToken -match '^\d{4}-\d{2}-\d{2}$' -and $dateToken -ge $Since) {
        $filteredLines.Add($line)
    }
}

Write-SeedFile -Path $seedCsv -Lines $filteredLines.ToArray()
Write-Host "==> Wrote $($filteredLines.Count - 1) row(s) to $seedCsv." -ForegroundColor Green

Show-SeedSummary -Path $seedCsv

$parsedRows = @(Import-Csv -Path $seedCsv | Where-Object { -not [string]::IsNullOrWhiteSpace($_.Date) })
Check-LoaderMappings -LoaderPath $loaderCs -Rows $parsedRows

if ($parsedRows.Count -gt 0) {
    Write-Host ""
    Write-Host "REMINDER: Do NOT commit personal workout rows. Run 'scripts\seed-fitnotes.ps1 -Clear' before committing or publishing a release." -ForegroundColor Yellow
}
