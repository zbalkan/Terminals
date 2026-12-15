# System requirements

## Windows and .NET Framework

Terminals targets .NET Framework 4.8.1 and the desktop executable is built for AnyCPU without preferring 32-bit execution. On x64 Windows it runs as a 64-bit process. Use a currently supported Windows desktop environment that supports .NET Framework 4.8.1, with native components compatible with the application process architecture. Automated functional tests cover x86 and x64 processes on x64 Windows; this does not establish support for 32-bit Windows installations. The automated build and packaging environment is Windows Server 2022; this does not certify every Windows edition or architecture for interactive use.

See Microsoft's [framework and Windows compatibility matrix](https://learn.microsoft.com/en-us/dotnet/framework/install/versions-and-dependencies) and [installation guidance](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-and-server). Install the 4.8.1 runtime if it is not already present. Neither distribution installs the runtime. Windows XP and earlier .NET Framework versions are not supported by this build. Windows on Arm and Wine are not qualified.

## Optional feature prerequisites

| Feature | Prerequisite |
|---|---|
| RDP | Windows Remote Desktop ActiveX control (`mstscax.dll`), registered and available to the application process. Terminals ships generated managed interop wrappers, not the Windows control itself. |
| SSH and Telnet (PuTTY) | Independently installed [PuTTY](https://www.chiark.greenend.org.uk/~sgtatham/putty/). Pageant and PuTTYgen are optional. Password entry is interactive; stored passwords are not passed on the command line. |
| SSH (Windows OpenSSH) | Windows OpenSSH client (`ssh.exe`) installed or enabled. |
| VNC | Independently installed TightVNC, UltraVNC, TigerVNC or RealVNC viewer. See the [viewer configuration documentation](https://github.com/zbalkan/Terminals/blob/master/Docs/External-VNC-Viewers.md). |
| Citrix | Independently installed Citrix Workspace with an appropriate account/store configuration. See the [Workspace documentation](https://github.com/zbalkan/Terminals/blob/master/Docs/Citrix-Workspace.md). |
| Packet capture | Compatible [Npcap](https://npcap.com/) driver and user-mode library matching the application process architecture; capture permissions depend on driver installation and configuration. Npcap is not bundled. Obtain it separately and comply with its [license](https://npcap.com/oem/). |
| SQL persistence | An accessible, compatible SQL Server instance and appropriate database permissions. File persistence does not require SQL Server. |

Legacy VMRC, RAS, embedded ICA and HTTP connection launch functionality have been retired. External clients remain subject to their own licenses and supported operating systems. Do not install obsolete clients solely to use older favorites.

## Installation and data

The Inno installer requires administrative privileges and uses user-profile data storage. The portable ZIP uses portable data storage; extract it to a writable directory. Back up existing favorites, groups, credentials and configuration before upgrading. The installer refuses legacy MSI installations and destinations containing portable Data directories. Uninstall the old MSI only after securing a backup; no automatic MSI-to-Inno data migration is provided.

See [packaging and transition safeguards](https://github.com/zbalkan/Terminals/blob/master/Docs/Inno-packaging-transition.md).

## Licensing

See the accompanying LICENSE.md for the project's existing license. Third-party libraries retain their respective licenses. Obtain external clients separately; the distribution does not include their installers or the Npcap driver.
