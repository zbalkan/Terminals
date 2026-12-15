# Changelog

## [5.0.0] - Unreleased

This major release modernises Terminals while retaining its core remote connection management functionality, existing favourites, groups, credentials and connection history.

### Breaking changes

- Terminals now requires .NET Framework 4.8.1.
- The application is built for AnyCPU without preferring 32-bit execution; native dependencies must match the running process architecture.
- The Windows Installer (MSI) package has been replaced by an Inno Setup installer.
- Existing MSI installations must be uninstalled before installing the new version. Back up application data before upgrading.
- SSH, Telnet, VNC and Citrix Workspace connections require independently installed client applications.
- Legacy VMRC, RAS, embedded Citrix ICA and HTTP connections are no longer supported.
- External connections open in their respective client applications rather than embedded Terminals tabs.
- Third-party plugins may require rebuilding or modification for compatibility with the current application.

### Added

- Windows OpenSSH support as an alternative to PuTTY for SSH connections.
- Support for PuTTY, Pageant and PuTTYgen executable configuration.
- Support for TightVNC, UltraVNC, TigerVNC and RealVNC external viewers.
- Citrix Workspace support for launching published applications and desktops.
- Configurable RDP server authentication policies.
- On-demand Remote Desktop Services session discovery, with explicit refresh and retry.
- SHA-256 checksums for distribution files.
- Updated installation, configuration and migration documentation.

### Changed

- Replaced the previous connection tab component with native Windows Forms controls.
- Updated the Office 2007 themes, retaining Silver, Blue and Black. Silver is the default.
- Replaced the Ping and Traceroute charting component with the .NET Framework chart control.
- Improved application responsiveness during network scanning, remote management operations and external client launches.
- Updated SQL Server configuration to use a named database rather than attaching a bundled database file.
- Improved handling of historical configuration and connection formats.
- Updated release notifications to use the maintained Terminals repository.
- Simplified plugin configuration and external executable discovery.
- Improved application startup, shutdown and connection lifecycle handling.
- Screen captures are stored in PNG format.

### Security

- Network Level Authentication (NLA) is enabled by default for new RDP connections.
- New RDP connections warn about server authentication failures and allow the user to decide whether to continue.
- Clipboard redirection remains enabled by default. Drive, printer, port and smart card redirection are disabled by default.
- Remote audio playback is disabled by default for new RDP connections.
- New PuTTY SSH connections use SSH-2 by default.
- SSH agent forwarding, X11 forwarding and compression are disabled by default.
- Stored passwords are no longer passed to PuTTY or external VNC viewers through command-line arguments.
- Citrix Workspace authentication is handled independently by the Citrix client.
- Improved master password verification and handling of malformed credential data.
- Removed obsolete components and unsafe binary serialisation mechanisms.
- Updated third-party dependencies and removed unnecessary bundled libraries.

New connection defaults do not automatically overwrite existing favourites, imported settings or saved connection templates.

### Fixed

#### Connections and favourites

- Corrected RDP authentication settings during connection copying, import, export and persistence.
- Fixed connection settings being lost when protocol-specific options were unavailable.
- Improved reliability when saving favourites and groups.
- Corrected group hierarchy updates and deletion behaviour.
- Fixed cases where failed database operations could incorrectly appear successful.
- Corrected file-based favourites and group updates following external file changes.
- Improved credential persistence and protection against overwriting unreadable credential files.
- Corrected notification ordering following failed persistence operations.

#### User interface

- Fixed connection tab activation, closing, detachment and restoration issues.
- Corrected menu bar and favourites toolbar visibility and positioning.
- Improved theme consistency across menus and application controls.
- Fixed screen capture navigation and destination settings.
- Improved capture gallery preview, deletion and file handling.
- Corrected connection history refresh behaviour.

#### Network tools

- Improved cancellation and error handling during network scans.
- Corrected port scanning session boundaries and result handling.
- Improved remote service and network share management responsiveness.
- Improved packet capture resource management.
- Corrected Remote Desktop Services session discovery and failure handling.
- Improved handling of unreachable hosts and insufficient permissions.

#### Installation and migration

- Improved backup and recovery handling during historical configuration upgrades.
- Fixed configuration serialisation failures that could result in data loss.
- Improved startup handling of malformed configuration and credential files.
- Added safeguards against installing over an existing portable data directory.
- Added safeguards against conflicting legacy MSI installations.

### Removed

- Microsoft Virtual Server VMRC connections.
- Remote Access Service (RAS) connections.
- Embedded Citrix ICA ActiveX connections.
- Unencrypted HTTP connection support.
- Embedded SSH, Telnet and VNC client components replaced by external clients.
- Legacy TCP-based favourites sharing.
- Obsolete Amazon S3 and Flickr integrations.
- Historical RSS functionality.
- Legacy MSI and Chocolatey packaging.
- Obsolete automatic update mechanisms, superseded by release notifications.

### Upgrade notes

- Back up favourites, credentials, configuration files, captures and SQL databases before upgrading.
- Close all running Terminals instances before migrating application data.
- Install any external connection clients required by your environment.
- Existing retired-protocol favourites remain readable where supported by historical migration functionality, but cannot be used to establish connections.
- Create new Citrix Workspace favourites for published applications and desktops rather than attempting to launch historical ICA favourites.
- Verify HTTPS endpoints before replacing historical HTTP favourites.
- Existing SQL databases are not automatically migrated or converted to a new schema.
- External client process creation does not guarantee successful remote authentication or session establishment.

Consult the [system requirements](Docs/System-Requirements.md), [installation and upgrade guidance](Docs/Inno-packaging-transition.md) and [backup and restore instructions](Docs/Backup-and-restore-settings-files.md) before upgrading.

### Known limitations

- Windows on Arm and Wine have not been qualified.
- External client functionality depends on the installed client version and configuration.
- Historical credential migration may require the original Windows user account or master password.
- The existing credential storage format is retained for compatibility.
- File-based persistence does not guarantee crash-atomic writes during power loss or storage failure.

## [4.0.1] and earlier

Historical releases and their associated changes are available from the [original Terminals project](https://github.com/Terminals-Origin/Terminals/releases).
