# Terminals

Terminals is a Windows multi-session remote connection manager with favorites, groups, connection history, credential management, file and SQL persistence, and network diagnostic tools.

## Downloads and installation

See [releases](https://github.com/zbalkan/Terminals/releases) for published versions. The maintained distribution formats are an Inno Setup installer and a portable ZIP.

Read the [system requirements](Docs/System-Requirements.md) and [installation and upgrade guidance](Docs/Inno-packaging-transition.md) before upgrading. Back up existing user data; legacy MSI installations are not migrated automatically.

## Connection support

| Connection | Implementation |
|---|---|
| RDP | Embedded Windows Remote Desktop ActiveX |
| SSH and Telnet | External PuTTY; Windows OpenSSH for SSH |
| VNC | Supported external VNC viewer |
| Citrix Workspace | External Workspace launcher |
| HTTPS | HTTPS web connection |

Legacy VMRC, RAS, embedded ICA and HTTP launch support are retired. External clients require separate installation and authentication as applicable.

## Documentation

- [User documentation](Docs/User-documentation.md)
- [Feature overview](Docs/Features-and-Screen-shots.md)
- [Developer guide](Docs/Developer-guide.md)
- [Backup and restore](Docs/Backup-and-restore-settings-files.md)
- [Third-party notices](THIRD-PARTY-NOTICES.txt)

## Project and license

Originally developed on CodePlex, Terminals was migrated to [Terminals-Origin/Terminals](https://github.com/Terminals-Origin/Terminals). Original release history and contributor attribution remain in Git history.

See [LICENSE.md](LICENSE.md).
