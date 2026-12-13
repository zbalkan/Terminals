# Installation and upgrades

Terminals is distributed as an Inno Setup installer and a portable ZIP. See [system requirements](System-Requirements.md).

## Installation

The installer requires administrative privileges and uses user-profile data storage. Extract the portable ZIP to a writable directory; it stores data beside the executable. Do not install into a portable directory containing a Data folder.

## Upgrading or changing distribution type

1. Close Terminals and [back up all user data](Backup-and-restore-settings-files.md), including separately configured files and SQL data where applicable.
2. If a legacy MSI installation exists, uninstall it after securing the backup. The installer blocks legacy MSI installations and does not migrate their data automatically.
3. Install or extract the new distribution into an appropriate directory.
4. Restore compatible data to the appropriate location if needed. Retain the original backup until startup, favorites, groups and credential access have been verified.

Keep the distribution's supplied configuration and logging settings. Portable and installed distributions use different data locations. Historical data formats may require migration and the original master password; do not assume that downgrading preserves compatibility.

## URI association

Terminals updates its per-user trm:// handler on startup under HKCU\Software\Classes\TRM when the command differs from the running executable. The uninstaller removes the association only for its process account and only if it points to the installation being removed. Other users' associations may remain.
