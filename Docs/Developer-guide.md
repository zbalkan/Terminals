# Developer guide

## Build environment

Use Windows with Visual Studio/MSBuild, the .NET Framework 4.8.1 targeting pack, and Windows x86 Remote Desktop ActiveX available for wrapper generation. Install Inno Setup 7 or set INNO_ISCC_PATH to the compiler executable.

Run `Build/Build.ps1` from Visual Studio Developer PowerShell. It checks MSBuild and Inno prerequisites before deleting Build/Output, restores dependencies, builds Source/Terminals.sln in Release configuration and creates both distribution packages. Build/PackageFiles.ps1 defines the shared payload. Generated interop wrappers and restored packages are build outputs, not checked-in binaries.

## Qualification

GitHub Actions runs the Release build, database and file/general MSTest partitions, packaging checks, installer safety tests, dependency evidence and source archives. Database tests use SQL Server LocalDB. Inspect exact-commit workflow results before integration or publication.

The [interactive UI smoke tests](../Source/Tests.UI/README.md) require a Windows interactive desktop. Compiling them in CI does not execute them. Real connection acceptance requires corresponding remote services and independently installed clients.

## Project structure

Terminals contains the desktop UI, persistence and tools; Terminals.Common defines connection contracts; Terminals.External contains retained shared helpers and rendering. Five first-party plugin projects provide RDP, PuTTY, VNC, HTTPS and Citrix Workspace support. Tests and Tests.UI provide automated and interactive coverage. See [plugin development](WriteNewPlugin.md).

Consult [third-party notices](../THIRD-PARTY-NOTICES.txt) and [system requirements](System-Requirements.md).

## Contributions

Follow the repository .editorconfig. Keep changes focused, preserve historical persistence and migration contracts, and include regression tests for correctness fixes. Release publication requires explicit preparation, including versioning, licensing and signing checks.
