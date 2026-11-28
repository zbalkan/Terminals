using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Security;
using Terminals.Services;

namespace Terminals.Updates
{
    internal class V20Upgrade : IVersionUpgrade
    {
        private readonly Settings settings;

        private readonly IPersistence persistence;

        private readonly ConnectionManager connectionManager;

        internal V20Upgrade(Settings settings, IPersistence persistence, ConnectionManager connectionManager)
        {
            this.connectionManager = connectionManager;
            this.persistence = persistence;
            this.settings = settings;
        }

        public bool NeedExecute()
        {
            Version version = this.settings.ConfigVersion;
            return (version != null && version < new Version(2, 1, 0, 0)) ||
                (version == null && HasLegacySourceConfiguration());
        }

        public void Upgrade()
        {
            var filePersistence = this.persistence as FilePersistence;
            if (filePersistence == null)
                throw new InvalidOperationException("Version 2 migration requires file persistence.");

            bool relocate = this.settings.ConfigVersion == null && HasLegacySourceConfiguration();
            var locations = this.settings.FileLocations;
            var files = new[]
            {
                locations.Configuration, locations.Credentials, locations.Favorites,
                FileLocations.HistoryFullFileName, FileLocations.ToolStripsFullFileName
            };
            string oldThumbs = GetOldDataFullPath(FileLocations.THUMBS_DIRECTORY);
            string newThumbs = FileLocations.ThumbsDirectoryFullPath;
            bool moveThumbs = relocate && Directory.Exists(oldThumbs) && !SamePath(oldThumbs, newThumbs);
            bool hadThumbsDirectory = Directory.Exists(newThumbs);
            if (relocate)
            {
                var source = XDocument.Load(GetOldDataFullPath(FileLocations.CONFIG_FILENAME));
                var section = source.Root == null ? null : source.Root.Element("settings");
                if (section == null)
                    throw new InvalidDataException("Legacy configuration has no settings section.");
                var storedVersion = (string)section.Attribute("ConfigVersion");
                Version legacyVersion;
                if (!string.IsNullOrEmpty(storedVersion) &&
                    (!Version.TryParse(storedVersion, out legacyVersion) || legacyVersion >= new Version(2, 1, 0, 0)))
                    throw new InvalidDataException("Source configuration is not a version 2 legacy configuration. Select the correct configuration file.");
                ValidateDestination(GetOldDataFullPath(FileLocations.CONFIG_FILENAME), locations.Configuration, true);
                ValidateDestination(GetOldDataFullPath(FileLocations.CREDENTIALS_FILENAME), locations.Credentials, false);
                ValidateDestination(GetOldDataFullPath(FileLocations.HISTORY_FILENAME), FileLocations.HistoryFullFileName, false);
                ValidateDestination(GetOldDataFullPath(FileLocations.TOOLSTRIPS_FILENAME), FileLocations.ToolStripsFullFileName, false);
                if (moveThumbs && hadThumbsDirectory && Directory.EnumerateFileSystemEntries(newThumbs).Any())
                    throw new IOException("Migration would replace an existing thumbnails directory: " + newThumbs);
            }

            bool previousSettings = settings.StrictFileAccess;
            bool previousPersistence = filePersistence.StrictFileAccess;
            settings.StrictFileAccess = true;
            filePersistence.StrictFileAccess = true;
            try
            {
                ExecuteWithFileBackups(files, () =>
                {
                    bool movedThumbs = false;
                    try
                    {
                        if (relocate)
                        {
                            // Keep the original legacy files intact as recovery copies.
                            CopyLegacyFile(GetOldDataFullPath(FileLocations.HISTORY_FILENAME), FileLocations.HistoryFullFileName);
                            CopyLegacyFile(GetOldDataFullPath(FileLocations.TOOLSTRIPS_FILENAME), FileLocations.ToolStripsFullFileName);
                            CopyLegacyFile(GetOldDataFullPath(FileLocations.CREDENTIALS_FILENAME), locations.Credentials);
                            CopyLegacyFile(GetOldDataFullPath(FileLocations.CONFIG_FILENAME), locations.Configuration, true);
                            if (moveThumbs)
                            {
                                if (hadThumbsDirectory) Directory.Delete(newThumbs, false);
                                Directory.Move(oldThumbs, newThumbs);
                                movedThumbs = true;
                            }
                        }
                        this.settings.ForceReload();
                        var contentUpgrade = new FilesV2ContentUpgrade(this.persistence, this.connectionManager, RequestPassword.KnowsUserPassword);
                        contentUpgrade.Run();
                        this.UpdateDefaultFavoriteUrl();
                        // The version is part of the same recoverable migration.
                        this.settings.ConfigVersion = Program.Info.Version;
                    }
                    catch (Exception migrationFailure)
                    {
                        try
                        {
                            if (movedThumbs)
                                Directory.Move(newThumbs, oldThumbs);
                            if (moveThumbs && hadThumbsDirectory && !Directory.Exists(newThumbs))
                                Directory.CreateDirectory(newThumbs);
                        }
                        catch (Exception recoveryFailure)
                        {
                            throw new AggregateException("Unable to restore thumbnails directory.", migrationFailure, recoveryFailure);
                        }
                        throw;
                    }
                });
            }
            finally
            {
                settings.StrictFileAccess = previousSettings;
                filePersistence.StrictFileAccess = previousPersistence;
            }
        }

        internal static void ExecuteWithFileBackups(IEnumerable<string> files, Action migrate)
        {
            string suffix = ".pre-v2-migration-" + Guid.NewGuid().ToString("N") + ".bak";
            var backups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in files.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (Directory.Exists(path))
                    throw new IOException("Expected a data file, not a directory: " + path);
                string backup = File.Exists(path) ? path + suffix : null;
                if (backup != null) File.Copy(path, backup, false);
                backups.Add(path, backup);
            }

            try
            {
                migrate();
            }
            catch (Exception failure)
            {
                var errors = new List<Exception> { failure };
                foreach (var entry in backups)
                {
                    try
                    {
                        if (entry.Value != null) File.Copy(entry.Value, entry.Key, true);
                        else if (File.Exists(entry.Key)) File.Delete(entry.Key);
                    }
                    catch (Exception restoreFailure)
                    {
                        errors.Add(restoreFailure);
                        Logging.Error("Unable to restore migration data: " + entry.Key, restoreFailure);
                    }
                }
                if (errors.Count > 1)
                    throw new AggregateException("Migration failed and recovery was incomplete. Retained backups: " + suffix, errors);
                throw new InvalidOperationException("Migration failed. Data file snapshots restored; backups retained: " + suffix, failure);
            }
        }

        internal static void ValidateDestination(string source, string destination, bool allowPristineConfig)
        {
            if (!File.Exists(source) || SamePath(source, destination)) return;
            if (Directory.Exists(destination))
                throw new IOException("Migration destination is a directory: " + destination);
            if (!File.Exists(destination)) return;
            if (allowPristineConfig && File.ReadAllText(destination) == Terminals.Properties.Resources.Terminals)
                return;
            throw new IOException("Migration would overwrite an existing data file: " + destination);
        }

        private static void CopyLegacyFile(string source, string destination, bool allowPristineConfig = false)
        {
            if (!File.Exists(source) || SamePath(source, destination)) return;
            ValidateDestination(source, destination, allowPristineConfig);
            File.Copy(source, destination, allowPristineConfig && File.Exists(destination));
        }

        private bool HasLegacySourceConfiguration()
        {
            string source = GetOldDataFullPath(FileLocations.CONFIG_FILENAME);
            string destination = this.settings.FileLocations.Configuration;
            return SamePath(destination, FileLocations.GetFullPath(FileLocations.CONFIG_FILENAME)) &&
                !SamePath(source, destination) && File.Exists(source);
        }

        private static bool SamePath(string left, string right)
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }

        private static string GetOldDataFullPath(string relativePath)
        {
            return Path.Combine(Program.Info.Location, relativePath);
        }

        /// <summary>
        /// Change the Terminals URL to the correct URL used for Terminals News as of version 2.0 RC1
        /// </summary>
        private void UpdateDefaultFavoriteUrl()
        {
            IFavorite newsFavorite = this.persistence.Favorites[FavoritesFactory.TerminalsReleasesFavoriteName];
            if (newsFavorite != null)
            {
                newsFavorite.ServerName = ExternalLinks.TerminalsReleasesUrl;
                this.persistence.Favorites.Update(newsFavorite);
            }
        }
    }
}