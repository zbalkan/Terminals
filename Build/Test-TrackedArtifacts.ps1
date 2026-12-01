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
foreach ($path in @($paths | Where-Object { $_ -match '\.csproj$' })) {
    [xml]$project = Get-Content -LiteralPath $path -Raw
    foreach ($node in $project.SelectNodes('//*[local-name()="SccProjectName" or local-name()="SccLocalPath" or local-name()="SccAuxPath" or local-name()="SccProvider" or local-name()="BootstrapperPackage"]')) {
        throw "Obsolete project metadata in ${path}: $($node.LocalName)"
    }
    foreach ($item in $project.SelectNodes('//*[@Include]')) {
        if ($item.LocalName -notin @('Compile','EmbeddedResource','Content','None','ProjectReference','EntityDeploy')) { continue }
        $include = $item.GetAttribute('Include')
        if ($include -match '\$\(|@\(|%\(|\*|\?|;') { continue }
        $resolved = Join-Path ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path))) $include
        if (-not (Test-Path -LiteralPath $resolved -PathType Leaf)) {
            throw "Missing explicit project file in ${path}: $include"
        }
    }
}

# Reject residual references to removed image assets. Generic resource names
# (e.g. amber) remain valid for the retained PNG representations.
$removedResourceReferences = 'amazon\.jpg|amber\.jpg|green\.jpg|red\.jpg|computer_security\.ico|ico101\.ico|Resources\.(HidePanel|ShowPanel)\b|(HidePanel|ShowPanel)\.png'
$PSNativeCommandUseErrorActionPreference = $false
$matches = @(git grep -n -I -i -E $removedResourceReferences -- Source)
$grepExit = $LASTEXITCODE
if ($grepExit -gt 1) { throw "Resource reference search failed: $grepExit" }
if ($grepExit -eq 0) {
    $matches | Write-Host
    throw 'Residual reference to removed image resource'
}

# The removed application resource copies remain available in their owning
# plugins, so check only application consumers and explicit resource references.
$duplicateResourceReferences = 'Resources\.(treeIcon_(ssh|telnet|rdp|vnc|http)|vnc|folder|Progress|server_network)\b|Resources[/\\](treeIcon_(ssh|telnet|rdp|vnc|http)|vnc|folder|Progress|server_network)\.(png|gif)'
$matches = @(git grep -n -I -i -E $duplicateResourceReferences -- Source/Terminals)
$grepExit = $LASTEXITCODE
if ($grepExit -gt 1) { throw "Application resource search failed: $grepExit" }
if ($grepExit -eq 0) {
    $matches | Write-Host
    throw 'Residual consumer of removed application resource copy'
}
$fixtureReferences = 'DockerLab|id_rsa\.ppk|Resources[/\\]TestData[/\\](Credentials|History)\.xml|TESTDATA_DIRECTORY[[:space:]]*\+[[:space:]]*"(Credentials|History)\.xml"'
$matches = @(git grep -n -I -i -E $fixtureReferences -- Source .github)
$grepExit = $LASTEXITCODE
if ($grepExit -gt 1) { throw "Fixture search failed: $grepExit" }
if ($grepExit -eq 0) {
    $matches | Write-Host
    throw 'Residual consumer of removed test fixture or laboratory'
}

Write-Host "BIN-01: checked $($paths.Count) tracked paths; no prohibited artifacts found."
# git grep returns 1 for the expected absence of matches.
$global:LASTEXITCODE = 0
