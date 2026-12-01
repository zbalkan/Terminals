# BIN-01: examine only committed paths. Ignore untracked/restored build outputs.
# Do not ban legitimate images, source files, key fixtures, or test archives by default.
$ErrorActionPreference = 'Stop'
$paths = @(git ls-files --cached --full-name)
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed' }

$violations = @($paths | Where-Object {
    $path = $_ -replace '\\', '/'
    $path -match '(?i)(^|/)(?:bin|obj)/' -or
    $path -match '(?i)\.(?:dll|exe|ocx|msi|pdb|nupkg|vspscc|vssscc)$'
})
if ($violations.Count -gt 0) {
    Write-Host 'Prohibited tracked build artifacts or legacy source-control bindings:'
    $violations | ForEach-Object { Write-Host "  $_" }
    throw "BIN-01 tracked-artifact guard found $($violations.Count) violation(s)."
}
# Reject obsolete project-level source-control bindings and retired explicit items.
foreach ($path in @($paths | Where-Object { $_ -match '\.csproj $($paths.Count) tracked paths; no prohibited artifacts found."
 })) {
    [xml]$project = Get-Content -LiteralPath $path -Raw
    foreach ($node in $project.SelectNodes('//*[local-name()="SccProjectName" or local-name()="SccLocalPath" or local-name()="SccAuxPath" or local-name()="SccProvider" or local-name()="BootstrapperPackage"]')) {
        throw "Obsolete project metadata in ${path}: $($node.LocalName)"
    }
    foreach ($item in $project.SelectNodes('//*[@Include]')) {
        if ($item.LocalName -notin @('Compile','EmbeddedResource','Content','None','ProjectReference','EntityDeploy')) { continue }
        $include = $item.GetAttribute('Include')
        if ($include -match '\$\(|@\(|%\(|\*|\?|;') { continue }
        $resolved = Join-Path (Split-Path -Parent $path) $include
        if (-not (Test-Path -LiteralPath $resolved -PathType Leaf)) {
            throw "Missing explicit project file in ${path}: $include"
        }
    }
}
Write-Host "BIN-01: checked $($paths.Count) tracked paths; no prohibited artifacts found."
