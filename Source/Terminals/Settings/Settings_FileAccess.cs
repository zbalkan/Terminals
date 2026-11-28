using System;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Terminals.Common.Configuration;
using Terminals.Data;
using Terminals.Properties;
using SysConfig = System.Configuration;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Linq;
using System.Linq;

namespace Terminals.Configuration
{
    internal delegate void ConfigurationChangedHandler(ConfigurationChangedEventArgs args);

    internal partial class Settings
    {
        /// <summary>
        /// Informs lisseners, that configuration file was changed by another application
        /// or another Terminals instance. In this case all cached not saved data are lost.
        /// </summary>
        internal event ConfigurationChangedHandler ConfigurationChanged;

        private readonly FileLocations fileLocations;
        internal FileLocations FileLocations
        {
            get { return fileLocations; }
        }

        private System.Configuration.Configuration _config = null;

        private System.Configuration.Configuration Config
        {
            get
            {
                if (_config == null)
                    _config = GetConfiguration();

                return _config;
            }
        }

        private IDataFileWatcher fileWatcher;

        /// <summary>
        /// Prevent concurent updates on config file by another program
        /// </summary>
        private static readonly Mutex fileLock = new Mutex(false, "Terminals.CodePlex.com.Settings");

        /// <summary>
        /// Flag informing, that configuration shouldnt be saved imediately, but after explicit call
        /// This increases performance for 
        /// </summary>
        private bool delayConfigurationSave;

        internal bool StrictFileAccess { get; set; }

        private Func<string, IDataFileWatcher> initializeFileWatcher;

        internal Settings() : this(p => new DataFileWatcher(p))
        {
        }

        internal Settings(IDataFileWatcher fileWatcher) : this(p => fileWatcher)
        {
        }

        private Settings(Func<string, IDataFileWatcher> initializeFileWatcher)
        {
            this.fileLocations = new FileLocations(this);
            this.initializeFileWatcher = initializeFileWatcher;
            this.fileLocations.ConfigFileChanged += this.ConfigFilePathChanged;
        }

        /// <summary>
        /// Real filewatch works, only, if the path is correctly configured.
        /// Changing the path after the watch is created, doesnt raise any event.
        /// </summary>
        private void ConfigFilePathChanged(object sender, FileChangedEventArgs e)
        {
            this.fileWatcher = this.initializeFileWatcher(e.NewPath);
            this.fileWatcher.FileChanged += new EventHandler(ConfigFileChanged);
        }

        private void ConfigFileChanged(object sender, EventArgs e)
        {
            if (delayConfigurationSave || !File.Exists(fileLocations.Configuration))
                return;

            ConfigurationChangedEventArgs args;
            try
            {
                // A transient or malformed external write must not invoke destructive startup recovery.
                var previous = Config.GetSection("settings") as TerminalsConfigurationSection;
                var candidate = OpenConfiguration();
                var section = candidate.GetSection("settings") as TerminalsConfigurationSection;
                if (previous == null || section == null)
                    throw new ConfigurationErrorsException("Missing settings section.");
                args = ConfigurationChangedEventArgs.CreateFromSettings(previous, section);
                _config = candidate;
                ExternalExecutablePaths.Putty = section.PuttyExecutablePath;
                ExternalExecutablePaths.Pageant = section.PageantExecutablePath;
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to reload externally changed configuration; retaining last valid settings.", exception);
                return;
            }
            FireConfigurationChanged(args);
        }

        private void FireConfigurationChanged(ConfigurationChangedEventArgs args)
        {
            if (ConfigurationChanged != null)
            {
                ConfigurationChanged(args);
            }
        }

        /// <summary>
        /// Because filewatcher is created before the main form in GUI thread.
        /// This lets to fire the file system watcher events in GUI thread. 
        /// </summary>
        internal void AssignSynchronizationObject(ISynchronizeInvoke synchronizer)
        {
            fileWatcher.AssignSynchronizer(synchronizer);
        }

        internal void ForceReload()
        {
            _config = GetConfiguration();
            TerminalsConfigurationSection section = GetSection();
            ExternalExecutablePaths.Putty = section.PuttyExecutablePath;
            ExternalExecutablePaths.Pageant = section.PageantExecutablePath;
        }

        /// <summary>
        /// Prevents save configuration after each change. After this call, no settings are saved
        /// into config file, until you call SaveAndFinishDelayedUpdate.
        /// This dramatically increases performance. Use this method for batch updates.
        /// </summary>
        internal void StartDelayedUpdate()
        {
            delayConfigurationSave = true;
        }

        /// <summary>
        /// Stops prevent write changes into config file and immediately writes last state.
        /// Usually the changes are saved immediately
        /// </summary>
        internal void SaveAndFinishDelayedUpdate()
        {
            delayConfigurationSave = false;
            SaveImmediatelyIfRequested();
        }

        private void SaveImmediatelyIfRequested()
        {
            if (!delayConfigurationSave)
            {
                try
                {
                    fileLock.WaitOne();  // lock the file for changes by other application instance
                    Save();
                }
                catch (Exception exception)
                {
                    Logging.Error("Config file access failed by save.", exception);
                    if (StrictFileAccess) throw;
                }
                finally
                {
                    fileLock.ReleaseMutex();
                }
            }
        }

        private void Save()
        {
            fileWatcher.StopObservation();
            try
            {
                Config.Save();
            }
            finally
            {
                fileWatcher.StartObservation();
            }
            Debug.WriteLine(String.Format("Terminals.config file saved."));
        }

        private System.Configuration.Configuration GetConfiguration()
        {
            // An unassigned path is a programming error, not a corrupt configuration.
            // Never enter recovery or overwrite files until startup has assigned it.
            if (String.IsNullOrEmpty(fileLocations.Configuration))
                throw new InvalidOperationException("Configuration file location is not initialized.");

            CreateConfigFileIfNotExist();
            return OpenConfiguration();
        }

        private void CreateConfigFileIfNotExist()
        {
            if (!File.Exists(fileLocations.Configuration))
                SaveDefaultConfigFile();
        }

        private ExeConfigurationFileMap CreateConfigFileMap()
        {
            ExeConfigurationFileMap configFileMap = new ExeConfigurationFileMap();
            configFileMap.ExeConfigFilename = fileLocations.Configuration;
            return configFileMap;
        }

        private System.Configuration.Configuration OpenConfiguration()
        {
            ExeConfigurationFileMap configFileMap = CreateConfigFileMap();
            fileLock.WaitOne();
            try
            {
                return ConfigurationManager.OpenMappedExeConfiguration(configFileMap, ConfigurationUserLevel.None);
            }
            finally
            {
                fileLock.ReleaseMutex();
            }
        }

        internal void SaveDefaultConfigFile()
        {
            string templateConfigFile = Resources.Terminals;
            File.WriteAllText(fileLocations.Configuration, templateConfigFile);
        }

        // Recover only unambiguous casing differences using the actual configuration schema.
        // Never remap through Settings setters: those perform I/O and can recursively recover.
        private static bool NormalizeAttributeNames(XElement element, Type schema)
        {
            if (element == null) return false;
            var names = schema.GetProperties()
                .SelectMany(property => property.GetCustomAttributes(typeof(ConfigurationPropertyAttribute), true)
                    .Cast<ConfigurationPropertyAttribute>())
                .Select(property => property.Name).Distinct(StringComparer.Ordinal).ToArray();
            bool changed = false;
            foreach (XAttribute attribute in element.Attributes().ToArray())
            {
                if (attribute.IsNamespaceDeclaration || attribute.Name.Namespace != XNamespace.None ||
                    names.Contains(attribute.Name.LocalName, StringComparer.Ordinal))
                    continue;
                var matches = names.Where(name => string.Equals(name, attribute.Name.LocalName,
                    StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length != 1) continue;
                if (element.Attribute(matches[0]) != null)
                    throw new ConfigurationErrorsException("Conflicting configuration attributes: " + attribute.Name);
                element.Add(new XAttribute(matches[0], attribute.Value));
                attribute.Remove();
                changed = true;
            }
            return changed;
        }

        private SysConfig.Configuration ImportConfiguration()
        {
            string path = fileLocations.Configuration;
            string original = File.ReadAllText(path);
            XDocument document = XDocument.Parse(original, LoadOptions.PreserveWhitespace);
            XElement root = document.Root == null ? null : document.Root.Element("settings");
            if (root == null)
                throw new ConfigurationErrorsException("Missing settings section in " + path);

            bool changed = NormalizeAttributeNames(root, typeof(TerminalsConfigurationSection));
            foreach (XElement favorite in root.Elements().Where(element =>
                element.Name == "favorites" || element.Name == "defaultFavorite").Elements("add"))
                changed |= NormalizeAttributeNames(favorite, typeof(FavoriteConfigurationElement));

            if (!changed)
                throw new ConfigurationErrorsException("No safe automatic configuration repair is available for " + path);

            string suffix = Guid.NewGuid().ToString("N");
            string staged = path + ".repair-" + suffix;
            string backup = path + ".backup-" + suffix;
            try
            {
                document.Save(staged);
                var map = new ExeConfigurationFileMap { ExeConfigFilename = staged };
                var candidate = ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);
                var section = candidate.GetSection("settings") as TerminalsConfigurationSection;
                if (section == null)
                    throw new ConfigurationErrorsException("Repaired configuration has no settings section.");
                // Force the collections to deserialize before replacing the original.
                section.Favorites.ToList();
                section.Tags.ToList();

                fileLock.WaitOne();
                try
                {
                    if (File.ReadAllText(path) != original)
                        throw new IOException("Configuration changed during repair; no replacement was made.");
                    fileWatcher.StopObservation();
                    try
                    {
                        File.Replace(staged, path, backup);
                    }
                    finally
                    {
                        fileWatcher.StartObservation();
                    }
                }
                finally
                {
                    fileLock.ReleaseMutex();
                }
                Logging.Info("Recovered configuration attribute names. Original retained at " + backup);
                return OpenConfiguration();
            }
            finally
            {
                if (File.Exists(staged)) File.Delete(staged);
            }
        }

        private TerminalsConfigurationSection GetSection()
        {
            if (String.IsNullOrEmpty(fileLocations.Configuration))
                throw new InvalidOperationException("Configuration file location is not initialized.");

            try
            {
                var section = Config.GetSection("settings") as TerminalsConfigurationSection;
                if (section == null)
                    throw new ConfigurationErrorsException("Missing settings section.");
                return section;
            }
            catch (ConfigurationErrorsException exception)
            {
                if (StrictFileAccess) throw;
                // Preserve the original on every unsupported or failed repair.
                try
                {
                    var candidate = ImportConfiguration();
                    var section = candidate.GetSection("settings") as TerminalsConfigurationSection;
                    if (section == null)
                        throw new ConfigurationErrorsException("Missing settings section.");
                    _config = candidate;
                    return section;
                }
                catch (Exception repairException)
                {
                    Logging.Error("Configuration could not be safely recovered.", repairException);
                    throw new ConfigurationErrorsException("Unable to read configuration: " +
                        fileLocations.Configuration + ". Original file preserved. " + exception.Message, exception);
                }
            }
        }
    }
}
