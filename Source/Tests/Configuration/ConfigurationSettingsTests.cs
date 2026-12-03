using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Configuration;
using Terminals.Common.Connections;
using Terminals.Connections;
using Terminals.Data;
using Tests.FilePersisted;
using Terminals.Plugins.Putty;

namespace Tests
{
    /// <summary>
    /// Till the Settings is static class we have not chance to isolate the other unit test.
    /// So we have to reset all settings possibly conflicting with other unit tests.
    /// Update passwords, are tested as part of Update config file.
    /// Favorites and groups have separate persistence and migration coverage.
    /// </summary>
    [TestClass]
    public class ConfigurationSettingsTests
    {
        private static readonly Guid favoriteA = new Guid("eb45aefd-138f-49ca-9c9e-ce5d5877ca62");
        private static readonly Guid favoriteB = new Guid("8dda2ccb-cfb9-4487-bab5-0da5319e1485");

        private Settings settings;

        private Mock<IDataFileWatcher> mockFileWatch;

        [ClassInitialize]
        public static void ClassSetUp(TestContext context)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
        }

        [TestInitialize]
        public void Setup()
        {
            mockFileWatch = new Mock<IDataFileWatcher>();
            settings = new Settings(this.mockFileWatch.Object);
            settings.FileLocations.AssignCustomFileLocations(string.Empty, string.Empty, string.Empty);
            // Reset previous test run changes in config fie
            settings.SaveDefaultConfigFile();
            settings.ForceReload();
        }

        [TestMethod]
        public void MissingConfiguration_IsCreatedFromEmbeddedSeed()
        {
            var directory = Path.Combine(Path.GetTempPath(), "TerminalsSeed-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string config = Path.Combine(directory, "Terminals.config");
                var isolated = new Settings(new Mock<IDataFileWatcher>().Object);
                isolated.FileLocations.AssignCustomFileLocations(config, Path.Combine(directory, "Favorites.xml"), Path.Combine(directory, "Credentials.xml"));
                Assert.IsFalse(File.Exists(config));
                var ignored = isolated.ConfigVersion;
                Assert.IsTrue(File.Exists(config));
                Assert.AreEqual(Terminals.Properties.Resources.Terminals, File.ReadAllText(config));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void UnassignedConfigurationPath_FailsWithoutAttemptingRecovery()
        {
            var uninitialized = new Settings(this.mockFileWatch.Object);
            var error = Assert.ThrowsExactly<InvalidOperationException>(() =>
            {
                var ignored = uninitialized.CitrixSelfServiceExecutablePath;
            });
            StringAssert.Contains(error.Message, "not initialized");
            this.mockFileWatch.Verify(watcher => watcher.StopObservation(), Times.Never);
        }

        [TestMethod]
        public void TrmProtocolHandler_QuotesExecutablePath()
        {
            Assert.AreEqual(@"""C:\Program Files\Terminals\Terminals.exe"" /reuse /url:""%1""",
                ProtocolHandler.BuildOpenCommand(@"C:\Program Files\Terminals\Terminals.exe"));
        }

        [TestMethod]
        public void Ssh_SaveDefaultFavorite_IsSaved()
        {
            var favorite = new FavoriteConfigurationElement();
            favorite.Protocol = SshConnectionPlugin.SSH; // avoid all default values
            settings.SaveDefaultFavorite(favorite);
            settings.ForceReload();
            var loaded = settings.GetDefaultFavorite();
            const string MESSAGE = "Newly saved default favorite has return last saved value.";
            Assert.AreEqual(SshConnectionPlugin.SSH, loaded.Protocol, MESSAGE);
        }

        [TestMethod]
        public void Rdp_SaveDefaultFavorite_ReloadPreservesExplicitSecurityAndTimeouts()
        {
            var favorite = new FavoriteConfigurationElement
            {
                Protocol = KnownConnectionConstants.RDP,
                EnableNLAAuthentication = false,
                EnableTLSAuthentication = true,
                RedirectClipboard = false,
                ConnectionTimeout = 30,
                OverallTimeout = 60,
                IdleTimeout = 45
            };
            settings.SaveDefaultFavorite(favorite);
            settings.ForceReload();

            var loaded = settings.GetDefaultFavorite();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(KnownConnectionConstants.RDP, loaded.Protocol);
            Assert.IsFalse(loaded.EnableNLAAuthentication);
            Assert.IsTrue(loaded.EnableTLSAuthentication);
            Assert.IsFalse(loaded.RedirectClipboard);
            Assert.AreEqual(30, loaded.ConnectionTimeout);
            Assert.AreEqual(60, loaded.OverallTimeout);
            Assert.AreEqual(45, loaded.IdleTimeout);
        }

        [TestMethod]
        public void Ssh_SaveDefaultFavorite_ReloadPreservesExplicitOptions()
        {
            var favorite = new FavoriteConfigurationElement
            {
                Protocol = SshConnectionPlugin.SSH,
                SshSessionName = "custom-session",
                SshEnablePagentAuthentication = true,
                SshEnablePagentForwarding = false,
                SshX11Forwarding = true,
                SshEnableCompression = true,
                SshVersion = (byte)SshVersion.SshVersion2
            };
            settings.SaveDefaultFavorite(favorite);
            settings.ForceReload();

            var loaded = settings.GetDefaultFavorite();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(SshConnectionPlugin.SSH, loaded.Protocol);
            Assert.AreEqual("custom-session", loaded.SshSessionName);
            Assert.IsTrue(loaded.SshEnablePagentAuthentication);
            Assert.IsFalse(loaded.SshEnablePagentForwarding);
            Assert.IsTrue(loaded.SshX11Forwarding);
            Assert.IsTrue(loaded.SshEnableCompression);
            Assert.AreEqual((byte)SshVersion.SshVersion2, loaded.SshVersion);
        }

        [TestMethod]
        public void NewMRU_AddUserMRu_IsSaved()
        {
            const string EXPECTED_USER_MRU = "ExpectedUserMRu";
            settings.AddUserMRUItem(EXPECTED_USER_MRU);
            settings.ForceReload();
            var firstUserMru = settings.MRUUserNames[0];
            Assert.AreEqual(EXPECTED_USER_MRU, firstUserMru, "Adding user name to MRU, has to return last saved value.");
        }

        [TestMethod]
        public void FileWatch_FileChanged_FiresConfigurationChanged()
        {
            bool eventReceived = false;
            settings.ConfigurationChanged += args => eventReceived = true;
            mockFileWatch.Raise(watch => watch.FileChanged += null, EventArgs.Empty);
            Assert.IsTrue(eventReceived, "When receiving file changed event, Settings have to fire configuration changed");
        }

        [TestMethod]
        public void FileWatch_InvalidExternalWrite_PreservesLastValidSettingsAndFile()
        {
            settings.PreferredSshClient = "WindowsOpenSSH";
            string path = settings.FileLocations.Configuration;
            string original = File.ReadAllText(path);
            bool eventReceived = false;
            settings.ConfigurationChanged += args => eventReceived = true;
            const string invalid = "<configuration><settings";
            try
            {
                File.WriteAllText(path, invalid);
                mockFileWatch.Raise(watch => watch.FileChanged += null, EventArgs.Empty);
                Assert.IsFalse(eventReceived);
                Assert.AreEqual(invalid, File.ReadAllText(path));
                Assert.AreEqual("WindowsOpenSSH", settings.PreferredSshClient);
            }
            finally
            {
                File.WriteAllText(path, original);
                settings.ForceReload();
            }
        }

        [TestMethod]
        public void LegacyAttributeCasing_RepairsKnownNamesAndPreservesTypedValues()
        {
            string path = settings.FileLocations.Configuration;
            string original = File.ReadAllText(path);
            string legacy = original.Replace("<settings>", "<settings configversion=\"4.0.1\" DEFAULTSORTPROPERTY=\"Protocol\" puttygenExecutablePath=\"C:\\Tools\\puttygen.exe\">");
            Assert.AreNotEqual(original, legacy);
            try
            {
                File.WriteAllText(path, legacy);
                settings.ForceReload();
                Assert.AreEqual(new Version(4, 0, 1), settings.ConfigVersion);
                Assert.AreEqual(SortProperties.Protocol, settings.DefaultSortProperty);
                Assert.AreEqual(@"C:\Tools\puttygen.exe", settings.PuttygenExecutablePath);
            }
            finally
            {
                File.WriteAllText(path, original);
                settings.ForceReload();
                foreach (string backup in Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".backup-*"))
                    File.Delete(backup);
            }
        }

        [TestMethod]
        public void UnknownConfigurationAttribute_FailsWithoutReplacingOriginal()
        {
            string path = settings.FileLocations.Configuration;
            string original = File.ReadAllText(path);
            string invalid = original.Replace("<settings>", "<settings unknownFutureAttribute=\"preserve me\">");
            Assert.AreNotEqual(original, invalid);
            try
            {
                File.WriteAllText(path, invalid);
                Assert.ThrowsExactly<System.Configuration.ConfigurationErrorsException>(() => settings.ForceReload());
                Assert.AreEqual(invalid, File.ReadAllText(path));
            }
            finally
            {
                File.WriteAllText(path, original);
                settings.ForceReload();
            }
        }

        [TestMethod]
        public void DumyControl_AssignSynchronizer_AssignesToFileWatch()
        {
            var expectedSynchronizer = new Control();
            mockFileWatch.Setup(watch => watch.AssignSynchronizer(expectedSynchronizer))
                         .Verifiable("The assigned synchronized wasnt delivered to the file watching service");
            settings.AssignSynchronizationObject(expectedSynchronizer);
            mockFileWatch.VerifyAll();
        }

        [TestMethod]
        public void DefaultSettings_Forms_DoesntReturnNull()
        {
            Assert.IsNotNull(settings.Forms, "The forms configuration always has to be accessible");
        }

        [TestMethod]
        public void EmptyCaptureRoot_SetGet_ReturnsDefaultRoot()
        {
            settings.CaptureRoot = string.Empty;
            const string MESSAGE = "Undefined capture root has to return default location";
            Assert.AreEqual(FileLocations.DefaultCaptureRootDirectory, settings.CaptureRoot, MESSAGE);
        }

        [TestMethod]
        public void ProtocolDefaultSortProperty_SetGet_IsSaved()
        {
            settings.DefaultSortProperty = SortProperties.Protocol;
            const string MESSAGE = "Get DefaultSortProperty has to return last saved value";
            Assert.AreEqual(SortProperties.Protocol, settings.DefaultSortProperty, MESSAGE);
            settings.DefaultSortProperty = SortProperties.ConnectionName;
        }

        [TestMethod]
        public void Vesion2_SetGet_IsSaved()
        {
            var expectedVersion = new Version(2, 0);
            settings.ConfigVersion = expectedVersion;
            Assert.AreEqual(expectedVersion, settings.ConfigVersion, "Get config file version has to return last saved value");
        }

        [TestMethod]
        public void TwoConnections_CreateSavedConnectionsList_AreSaved()
        {
            const string CONNECTION_B = "CONNECTION_B";
            var connecitonNames = new string[] {"FavoriteA", CONNECTION_B};
            settings.CreateSavedConnectionsList(connecitonNames);
            var saved = settings.SavedConnections;
            Assert.AreEqual(CONNECTION_B, saved[1], "Saved connections should correspond with last saved connections list.");
        }

        [TestMethod]
        public void FavoriteB_EditFavoriteButton_IsSaved()
        {
            settings.UpdateFavoritesToolbarButtons(new List<Guid>());
            settings.EditFavoriteButton(favoriteA, favoriteB, true);
            var savedButtons = settings.FavoritesToolbarButtons;
            Assert.AreEqual(favoriteB, savedButtons[0], "Loaded buttons should contain last saved buttons.");
        }

        [TestMethod]
        public void TwoFavorites_UpdateButtons_FiresSettingsChanged()
        {
            var favorites = new List<Guid>() { favoriteA, favoriteB };
            bool changeReported = false;
            settings.ConfigurationChanged += args => changeReported = true;
            settings.UpdateFavoritesToolbarButtons(favorites);
            Assert.IsTrue(changeReported, "Changing buttons has to fire event to report the imediate change");
        }

        [TestMethod]
        public void PreferredSshClient_SaveAndReload()
        {
            settings.PreferredSshClient = "WindowsOpenSSH";
            settings.ForceReload();
            Assert.AreEqual("WindowsOpenSSH", settings.PreferredSshClient);
            settings.PreferredSshClient = "PuTTY";
            settings.ForceReload();
            Assert.AreEqual("PuTTY", settings.PreferredSshClient);
        }

        [TestMethod]
        public void ExternalExecutablePaths_SaveAndReload()
        {
            settings.PuttyExecutablePath = @"C:\Tools\PuTTY\putty.exe";
            settings.PageantExecutablePath = @"C:\Tools\PuTTY\pageant.exe";
            settings.VncViewerExecutablePath = @"C:\Tools\TightVNC\tvnviewer.exe";
            settings.PreferredVncViewer = "TigerVNC";
            settings.UltraVncExecutablePath = @"C:\Tools\UltraVNC\vncviewer.exe";
            settings.TigerVncExecutablePath = @"C:\Tools\TigerVNC\vncviewer64.exe";
            settings.RealVncExecutablePath = @"C:\Tools\RealVNC\vncviewer.exe";
            settings.ForceReload();
            Assert.AreEqual(@"C:\Tools\PuTTY\putty.exe", settings.PuttyExecutablePath);
            Assert.AreEqual(@"C:\Tools\PuTTY\pageant.exe", settings.PageantExecutablePath);
            Assert.AreEqual(@"C:\Tools\TightVNC\tvnviewer.exe", settings.VncViewerExecutablePath);
            Assert.AreEqual("TigerVNC", settings.PreferredVncViewer);
            Assert.AreEqual(@"C:\Tools\UltraVNC\vncviewer.exe", settings.UltraVncExecutablePath);
            Assert.AreEqual(@"C:\Tools\TigerVNC\vncviewer64.exe", settings.TigerVncExecutablePath);
            Assert.AreEqual(@"C:\Tools\RealVNC\vncviewer.exe", settings.RealVncExecutablePath);
            settings.PuttyExecutablePath = string.Empty;
            settings.PageantExecutablePath = string.Empty;
            settings.VncViewerExecutablePath = string.Empty;
            settings.PreferredVncViewer = "TightVNC";
            settings.UltraVncExecutablePath = string.Empty;
            settings.TigerVncExecutablePath = string.Empty;
            settings.RealVncExecutablePath = string.Empty;
        }

        [TestMethod]
        public void SavedValue_ForceReload_IsLoaded()
        {
            this.AssertAskToReconnectReloaded(false, "Direct assignment of property saves the property to file");
        }

        [TestMethod]
        public void DelayedSave_ForceReload_LosesValue()
        {
            settings.StartDelayedUpdate();
            const string MESSAGE = "When delayed save was called, directly changing settings doesnt force save.";
            this.AssertAskToReconnectReloaded(true, MESSAGE);
            settings.SaveAndFinishDelayedUpdate();
        }

        private void AssertAskToReconnectReloaded(bool expectedValue, string message)
        {
            settings.AskToReconnect = false; // because default is true
            settings.ForceReload();
            Assert.AreEqual(expectedValue, settings.AskToReconnect, message);
            settings.AskToReconnect = true;
        }
    }
}
