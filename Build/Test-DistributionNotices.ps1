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
# Check the known binary product versions before archiving source in publication.
# ZedGraph's release tag follows the commit embedded in the shipped binaries.
$sourceVersions = @{
    'PacketDotNet/1.4.8' = '1.4.8+690707ce56d6e9c266daf6236c4f76ac5035334c'
    'ZedGraph/5.2.1' = '5.2.1+034c6a6212ad04e3beeadf4388cdd9f69cc82a81'
}
$checkedFiles = 0
$checkedSourceAssemblies = 0
foreach ($package in $report.MatchedPackages) {
    $label = $package.Package.Replace('/', ' ')
    if (-not $notice.Contains($label, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Distribution notices missing package version: $($package.Package)"
    }
    if ($package.RepositoryCommit -and -not $notice.Contains($package.RepositoryCommit, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Distribution notices missing recorded repository revision: $($package.Package)"
    }
    if ($sourceVersions.ContainsKey($package.Package)) {
        $expectedVersion = $sourceVersions[$package.Package]
        $payloadPaths = @($package.Payload)
        if ($payloadPaths.Count -eq 0) { throw "No source-qualified payload: $($package.Package)" }
        foreach ($payloadPath in $payloadPaths) {
            $actualVersion = (Get-Item -LiteralPath (Join-Path (Join-Path $root 'Release') $payloadPath)).VersionInfo.ProductVersion
            if ($actualVersion -cne $expectedVersion) {
                throw "Source revision mismatch: $payloadPath expected $expectedVersion, got $actualVersion"
            }
            $checkedSourceAssemblies++
        }
        Write-Host "Verified source version $expectedVersion for $($package.Package) ($($payloadPaths.Count) DLLs)"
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
foreach ($packageId in $sourceVersions.Keys) {
    if ($packageId -notin $report.MatchedPackages.Package) { throw "Source archive package missing or changed: $packageId" }
}
Write-Host "Verified source revision strings for $checkedSourceAssemblies DLL paths."
Write-Host "Verified notice references for $($report.MatchedPackages.Count) matched packages and $checkedFiles original legal files; redistribution review remains separate."
