# Verify completeness against restored evidence, not legal clearance.
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'Output'))
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($OutputDirectory)
$evidence = Join-Path $root 'DependencyEvidence'
function Read-NormalizedText([string]$path) {
    return [IO.File]::ReadAllText($path).Replace("`r`n", "`n").Trim()
}
$notice = Read-NormalizedText (Join-Path $root 'Release/THIRD-PARTY-NOTICES.txt')
$report = Get-Content -LiteralPath (Join-Path $evidence 'distribution-evidence.json') -Raw | ConvertFrom-Json
$checkedFiles = 0
foreach ($package in $report.MatchedPackages) {
    $label = $package.Package.Replace('/', ' ')
    if (-not $notice.Contains($label, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Distribution notices missing package version: $($package.Package)"
    }
    if ($package.RepositoryCommit -and -not $notice.Contains($package.RepositoryCommit, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Distribution notices missing recorded repository revision: $($package.Package)"
    }
    foreach ($relative in $package.LegalFiles) {
        $path = Join-Path (Join-Path $evidence $package.Package) $relative
        $original = Read-NormalizedText $path
        if ([string]::IsNullOrWhiteSpace($original) -or -not $notice.Contains($original, [StringComparison]::Ordinal)) {
            throw "Original package legal text absent from distribution notices: $($package.Package)/$relative"
        }
        $checkedFiles++
    }
}
Write-Host "Verified notice references for $($report.MatchedPackages.Count) matched packages and $checkedFiles original legal files; redistribution review remains separate."
