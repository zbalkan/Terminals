# Terminals

Terminals is a Windows multi-session remote connection manager. This maintained fork modernises the original Terminals project, preserving its favorites, groups, history, file and SQL persistence, credential management, RDP ActiveX sessions, and network tools.

## Current development and downloads

Development is preparing version 5.0.0. The maintained distributions are an Inno Setup installer and a portable ZIP. See the [releases of this fork](https://github.com/zbalkan/Terminals/releases) for published versions; a CI artifact is not a published release.

Read the [system requirements](Docs/System-Requirements.md) and [installation transition safeguards](Docs/Inno-packaging-transition.md) before upgrading. Back up existing user data. The installer does not automatically migrate a legacy MSI installation.

## Connection support

| Connection | Implementation |
|---|---|
| RDP | Embedded Windows Remote Desktop ActiveX |
| SSH and Telnet | Independently installed PuTTY; Windows OpenSSH is available for SSH |
| VNC | Independently installed supported VNC viewer |
| Citrix Workspace | External Workspace launcher |
| HTTPS | HTTPS web connection |

Legacy VMRC, RAS, embedded ICA and HTTP launch support are retired. Historical identifiers and compatible migration paths are retained where necessary. External tools have their own authentication and installation requirements.

## Documentation

- [User documentation](Docs/User-documentation.md)
- [Feature overview and historical screenshots](Docs/Features-and-Screen-shots.md)
- [Developer guide](Docs/Developer-guide.md)
- [Backup and restore](Docs/Backup-and-restore-settings-files.md)
- [Original project history](Docs/Welcome-To-Terminals.md)
- [Third-party notices](THIRD-PARTY-NOTICES.txt)

## Project history and license

The original project was developed on CodePlex and migrated to [Terminals-Origin/Terminals](https://github.com/Terminals-Origin/Terminals). Its release history and contributor attribution are preserved in Git history and the historical documentation. This fork is separate from the historical upstream release and Chocolatey channels.

See [LICENSE.md](LICENSE.md) for the existing project license.
