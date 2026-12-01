# Backup and restore settings files

Close Terminals before copying or replacing user files. Back up the entire applicable data directory and any separately configured files and capture folders before upgrading or restoring.

## Data locations

| Distribution | Default data location |
|---|---|
| Portable ZIP | Data directory beside Terminals.exe in a writable installation directory |
| Inno Setup installation | %LOCALAPPDATA%\\Robert_Chartier\\Terminals\\Data |

The application can use explicitly selected configuration, favorites and credentials paths. SQL persistence stores shared favorites and related data in the configured SQL Server database; use the corresponding database backup procedure as well. The application registers its trm URI handler in the current user's registry, so a data-directory backup is not a registry backup.

## Data files

| File | Purpose |
|---|---|
| Terminals.config | Application options, MRU lists and window state |
| Favorites.xml | File-persisted favorites and groups |
| Credentials.xml | Stored credential sets |
| History.xml | File-persisted connection history |
| ToolStrip.settings.config | Toolbar positions and requested visibility |
| LastUpdateCheck.txt | Last successful release-check date |
| Thumbs directory | Shortcut thumbnail files |
| Logs directory | Diagnostic logs, including CurrentLog.txt |

Captures and their .comments sidecars are stored in the separately configured capture root. Back them up if required. Stored passwords are protected by the configured credential mechanisms; backups still contain sensitive connection and credential material. Keep them access-controlled.

Restore into the appropriate location while the application is closed. Retain the original backup until startup, favorites, groups and credential access have been verified. See [installation and migration safeguards](Inno-packaging-transition.md). The [3.0 upgrade document](Upgrade-to-version-3.0.md) describes historical formats, not the current installer.
