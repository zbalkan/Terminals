# Record restored package metadata and actual payload provenance for license review.
# Evidence only: this report does not certify compliance or modify the distribution.
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'Output'))
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($OutputDirectory)
$release = Join-Path $root 'Release'
$evidence = Join-Path $root 'DependencyEvidence'
& (Join-Path $PSScriptRoot 'Assert-PackagePayload.ps1') -OutputDirectory $release
New-Item -ItemType Directory -Path $evidence -Force | Out-Null

$assetsPath = Join-Path $PSScriptRoot '../Source/Terminals/obj/project.assets.json'
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
$packages = @()
foreach ($key in ($assets.libraries.Keys | Sort-Object)) {
    $library = $assets.libraries[$key]
    if ($library.type -ne 'package') { continue }
    $packagePath = @($assets.packageFolders.Keys | ForEach-Object {
        Join-Path $_ $library.path
    } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1)
    if ($packagePath.Count -ne 1) { throw "Restored package not found: $key" }
    $packages += [pscustomobject]@{
        Key = $key
        Directory = $packagePath[0]
    }
}

# The remaining packages.config is not represented in the app's PackageReference assets.
[xml]$legacy = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Source/Terminals.Common/packages.config') -Raw
foreach ($package in $legacy.packages.package) {
    $key = "$($package.id)/$($package.version)"
    if ($packages.Key -contains $key) { continue }
    $directory = Join-Path $PSScriptRoot "../Source/packages/$($package.id).$($package.version)"
    if (-not (Test-Path -LiteralPath $directory -PathType Container)) {
        throw "Restored packages.config package not found: $key"
    }
    # packages.config restores do not necessarily expose a loose nuspec.
    # The same version is also restored by PackageReference in Tests. Use that
    # cache only if the actual legacy DLL and cached DLL have identical bytes.
    $nuspecs = @(Get-ChildItem -LiteralPath $directory -Filter '*.nuspec' -File)
    if ($nuspecs.Count -eq 0) {
        $cachePath = "$($package.id.ToLowerInvariant())/$($package.version)"
        $cache = @($assets.packageFolders.Keys | ForEach-Object {
            Join-Path $_ $cachePath
        } | Where-Object {
            (Test-Path -LiteralPath $_ -PathType Container) -and
            @(Get-ChildItem -LiteralPath $_ -Filter '*.nuspec' -File).Count -eq 1
        } | Select-Object -First 1)
        if ($cache.Count -ne 1) { throw "No metadata cache found for legacy package: $key" }
        $legacyDlls = @(Get-ChildItem -LiteralPath $directory -Filter '*.dll' -Recurse -File)
        if ($legacyDlls.Count -eq 0) { throw "No DLLs restored for legacy package: $key" }
        foreach ($dll in $legacyDlls) {
            $relative = [IO.Path]::GetRelativePath([IO.Path]::GetFullPath($directory), $dll.FullName)
            $cachedDll = Join-Path $cache[0] $relative
            if (-not (Test-Path -LiteralPath $cachedDll -PathType Leaf) -or
                (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash -ne
                (Get-FileHash -LiteralPath $cachedDll -Algorithm SHA256).Hash) {
                throw "Legacy and PackageReference cache DLLs differ: $key/$relative"
            }
        }
        Write-Host "Using identical restored PackageReference cache for legacy metadata: $key"
        $directory = $cache[0]
    }
    $packages += [pscustomobject]@{ Key = $key; Directory = [IO.Path]::GetFullPath($directory) }
}

# Match assembly bytes, not just package IDs or filenames. Keep unknown origins visible.
$payload = @(& (Join-Path $PSScriptRoot 'PackageFiles.ps1') |
    Where-Object { [IO.Path]::GetExtension($_) -ieq '.dll' } |
    ForEach-Object {
        $file = Join-Path $release $_
        [pscustomobject]@{
            Path = $_
            Name = [IO.Path]::GetFileName($_)
            Sha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
            Origins = @()
        }
    })
$matchedPackages = @()
foreach ($package in ($packages | Sort-Object Key)) {
    $matchedPayloadPaths = @()
    foreach ($file in (Get-ChildItem -LiteralPath $package.Directory -Filter '*.dll' -Recurse -File)) {
        $candidates = @($payload | Where-Object { $_.Name -ieq $file.Name })
        if ($candidates.Count -eq 0) { continue }
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        foreach ($candidate in $candidates) {
            if ($candidate.Sha256 -ne $hash) { continue }
            $relative = [IO.Path]::GetRelativePath($package.Directory, $file.FullName).Replace('\', '/')
            $candidate.Origins += "$($package.Key):$relative"
            $matchedPayloadPaths += $candidate.Path
        }
    }
    if ($matchedPayloadPaths.Count -eq 0) { continue }

    $destination = Join-Path $evidence $package.Key
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    $nuspecs = @(Get-ChildItem -LiteralPath $package.Directory -Filter '*.nuspec' -File)
    if ($nuspecs.Count -ne 1) { throw "Expected one nuspec for $($package.Key)" }
    $nuspec = $nuspecs[0]
    [xml]$metadata = Get-Content -LiteralPath $nuspec.FullName -Raw
    Copy-Item -LiteralPath $nuspec.FullName -Destination $destination -Force
    $license = $metadata.SelectSingleNode("//*[local-name()='metadata']/*[local-name()='license']")
    $licenseUrl = $metadata.SelectSingleNode("//*[local-name()='metadata']/*[local-name()='licenseUrl']")
    $repository = $metadata.SelectSingleNode("//*[local-name()='metadata']/*[local-name()='repository']")
    $copyright = $metadata.SelectSingleNode("//*[local-name()='metadata']/*[local-name()='copyright']")

    $legalFiles = @(Get-ChildItem -LiteralPath $package.Directory -Recurse -File |
        Where-Object { $_.Name -match '(?i)^(license|licence|notice|copying|copyright|third[-_ ]?party(?:[-_ ]?notices?)?)([._ -].*)?$' -and $_.Extension -notin @('.dll','.exe','.pdb') })
    if ($null -ne $license -and $license.GetAttribute('type') -eq 'file') {
        $declared = Join-Path $package.Directory $license.InnerText
        $full = [IO.Path]::GetFullPath($declared)
        $prefix = [IO.Path]::GetFullPath($package.Directory).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
        if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "License path escapes package directory: $($package.Key)"
        }
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { throw "Declared license file missing: $($package.Key)" }
        $legalFiles += Get-Item -LiteralPath $full
    }
    $legalPaths = @()
    foreach ($file in ($legalFiles | Sort-Object FullName -Unique)) {
        $relative = [IO.Path]::GetRelativePath($package.Directory, $file.FullName)
        $target = Join-Path $destination $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        $legalPaths += $relative.Replace('\', '/')
    }
    $entry = [pscustomobject]@{
        Package = $package.Key
        LicenseType = if ($null -ne $license) { $license.GetAttribute('type') } else { $null }
        License = if ($null -ne $license) { $license.InnerText } else { $null }
        LicenseUrl = if ($null -ne $licenseUrl) { $licenseUrl.InnerText } else { $null }
        Copyright = if ($null -ne $copyright) { $copyright.InnerText } else { $null }
        Repository = if ($null -ne $repository) { $repository.GetAttribute('url') } else { $null }
        RepositoryCommit = if ($null -ne $repository) { $repository.GetAttribute('commit') } else { $null }
        LegalFiles = @($legalPaths | Sort-Object)
        Payload = @($matchedPayloadPaths | Sort-Object -Unique)
    }
    $matchedPackages += $entry
    Write-Host "$($entry.Package): license=$($entry.LicenseType):$($entry.License); copyright=$($entry.Copyright); repository=$($entry.Repository); repository commit=$($entry.RepositoryCommit); license URL=$($entry.LicenseUrl); legal files=$($entry.LegalFiles -join ', '); payload=$($entry.Payload -join ', ')"
    if ($entry.LegalFiles.Count -eq 0) { Write-Host "  No packaged legal text found; upstream license/notice review required." }
}
foreach ($entry in $payload) {
    $entry.Origins = @($entry.Origins | Sort-Object -Unique)
    if ($entry.Origins.Count -eq 0) {
        Write-Host "Unmatched to restored NuGet package: $($entry.Path) (local/generated or unresolved origin)"
    }
}
[pscustomobject]@{
    RestoredPackages = @($packages.Key | Sort-Object -Unique)
    MatchedPackages = $matchedPackages
    PayloadAssemblies = $payload
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $evidence 'distribution-evidence.json') -Encoding utf8
Write-Host "Recorded $($matchedPackages.Count) matched packages and $($payload.Count) payload assemblies. Review copied legal files before redistribution."
