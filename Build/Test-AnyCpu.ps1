$ErrorActionPreference = 'Stop'
$root = Join-Path (Split-Path -Parent $PSScriptRoot) 'Build/Output/Release'
foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { $_.Name -match '^(Terminals.*\.(exe|dll)|MSTSCLib.dll|AxInterop.MSTSCLib.dll)$' }) {
    $assembly = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
    if ($assembly.ProcessorArchitecture -ne [Reflection.ProcessorArchitecture]::MSIL) { throw "Non-AnyCPU assembly: $($file.FullName) ($($assembly.ProcessorArchitecture))" }
    Write-Host "MSIL: $($file.FullName)"
}
$exe = Join-Path $root 'Terminals.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Missing Terminals.exe' }
$stream = [IO.File]::OpenRead($exe)
try {
    $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
    try {
        $flags = $pe.PEHeaders.CorHeader.Flags
        if (($flags -band 0x20002) -ne 0 -or ($flags -band 1) -eq 0) { throw "Unexpected CLR flags: $flags" }
        Write-Host "Terminals.exe CLR flags: $flags"
    } finally { $pe.Dispose() }
} finally { $stream.Dispose() }
