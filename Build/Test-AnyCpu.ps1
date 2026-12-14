$ErrorActionPreference = 'Stop'
$root = Join-Path (Split-Path -Parent $PSScriptRoot) 'Build/Output/Release'
$exe = Join-Path $root 'Terminals.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Missing Terminals.exe' }
foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { $_.Name -match '^(Terminals.*\.(exe|dll)|MSTSCLib.dll|AxInterop.MSTSCLib.dll)$' }) {
    $stream = [IO.File]::OpenRead($file.FullName)
    try {
        $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $headers = $pe.PEHeaders
            if ($null -eq $headers.CorHeader) { throw "Missing CLR header: $($file.FullName)" }
            $flags = [int]$headers.CorHeader.Flags
            $machine = $headers.CoffHeader.Machine
            $magic = $headers.PEHeader.Magic
            Write-Host "$($file.FullName): machine=$machine; format=$magic; CLR flags=$flags"
            if ($machine -ne [System.Reflection.PortableExecutable.Machine]::I386 -or
                $magic -ne [System.Reflection.PortableExecutable.PEMagic]::PE32 -or
                ($flags -band 0x20002) -ne 0 -or ($flags -band 1) -eq 0) {
                throw "Non-AnyCPU assembly: $($file.FullName)"
            }
        } finally { $pe.Dispose() }
    } finally { $stream.Dispose() }
}
