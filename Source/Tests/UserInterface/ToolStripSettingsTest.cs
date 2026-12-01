using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Configuration;

namespace Tests.UserInterface
{
    /// <summary>
    /// We dont care about the settings file location by default, because it points to the assembly directory
    /// </summary>
    [TestClass]
    public class ToolStripSettingsTest
    {
        private const int IRELEVANT_KEY = 1;
        private const int IRELEVANT_LEFT = 40;

        [TestMethod]
        public void NotExistingFile_Load_ReturnsNull()
        {
            ToolStripSettings loaded = ToolStripSettings.Load();
            Assert.IsNull(loaded, "We do nothing, when settings are loaded as null.");
        }

        [TestMethod]
        public void ReadOnlyFile_Save_ThrowsAnException()
        {
            try
            {
                Assert.ThrowsExactly<UnauthorizedAccessException>(() => AssertReadOnlyFileSave());

                
            }
            finally // test specific teardown
            {
                SetSettingsFileAttributes(FileLocations.ToolStripsFullFileName, FileAttributes.Archive);
            }
        }

        private static void AssertReadOnlyFileSave()
        {
            SetUpReadOnlySettingsFile();
            // content is not relevant here
            var newSettings = new ToolStripSettings();
            newSettings.Save();
            Assert.Fail("Save of read only file has to fail");
        }

        private static void SetUpReadOnlySettingsFile()
        {
            string settingsFile = FileLocations.ToolStripsFullFileName;
            File.WriteAllText(settingsFile, string.Empty);
            SetSettingsFileAttributes(settingsFile, FileAttributes.ReadOnly);
        }

        private static void SetSettingsFileAttributes(string settingsFile, FileAttributes attributes)
        {
            var fileInfo = new FileInfo(settingsFile);
            fileInfo.Attributes = attributes;
        }

        /// <summary>
        /// Simple roundtrip test of settings reload
        /// </summary>
        [TestMethod]
        public void PanelLocation_LoadFromSaved_ReadsSavedLocation()
        {
            SaveSampleSettings();
            var loaded = ToolStripSettings.Load();
            int loadedLeft = loaded[IRELEVANT_KEY].Left;
            Assert.AreEqual(IRELEVANT_LEFT, loadedLeft, "We need to be able read previously saved settings");
        }

        [TestMethod]
        public void XmlSerializer_RoundTrip_PreservesValues()
        {
            var values = new[] { "rdp", "ssh" };
            string xml = Unified.Serialize.SerializeXMLAsString(values);
            var restored = (string[])Unified.Serialize.DeSerializeXML(xml, typeof(string[]));
            CollectionAssert.AreEqual(values, restored);
        }

        [STATestMethod]
        public void FavoriteToolbar_EmptyAndFullscreen_DoNotChangeRequestedVisibility()
        {
            using (var container = CreateToolbarContainer())
            {
                var menu = container.ToolStripMenuItemShowHideFavoriteToolbar;
                var strip = container.FavoriteToolBar;
                container.UpdateFavoriteToolbarVisibility();
                Assert.IsTrue(menu.Checked);
                Assert.IsFalse(strip.Visible);
                strip.Items.Add("Favorite");
                container.UpdateFavoriteToolbarVisibility();
                Assert.IsTrue(strip.Visible);
                container.SetFavoriteToolbarSuppressed(true);
                Assert.IsFalse(strip.Visible);
                Assert.IsTrue(menu.Checked);
                container.SetFavoriteToolbarSuppressed(false);
                Assert.IsTrue(strip.Visible);
                menu.Checked = false;
                container.UpdateFavoriteToolbarVisibility();
                Assert.IsFalse(strip.Visible);
                strip.Items.Clear();
                strip.Items.Add("Another favorite");
                container.UpdateFavoriteToolbarVisibility();
                Assert.IsFalse(strip.Visible);
            }
        }

        [STATestMethod]
        public void FavoriteToolbar_EmptyLayoutRoundtrip_PreservesRequestedVisibility()
        {
            using (var container = CreateToolbarContainer())
            {
                var menu = container.ToolStripMenuItemShowHideFavoriteToolbar;
                var strip = container.FavoriteToolBar;
                container.UpdateFavoriteToolbarVisibility();
                var layout = container.CaptureLayout();
                menu.Checked = false;
                container.RestoreLayout(layout);
                Assert.IsTrue(menu.Checked);
                Assert.IsFalse(strip.Visible);
                strip.Items.Add("Favorite");
                container.UpdateFavoriteToolbarVisibility();
                Assert.IsTrue(strip.Visible);
                menu.Checked = false;
                container.UpdateFavoriteToolbarVisibility();
                layout = container.CaptureLayout();
                menu.Checked = true;
                container.RestoreLayout(layout);
                Assert.IsFalse(menu.Checked);
                Assert.IsFalse(strip.Visible);
            }
        }

        [STATestMethod]
        public void MenuBar_VisibilityAndLegacyLayout_KeepFixedDocking()
        {
            using (var form = new System.Windows.Forms.Form())
            using (var container = CreateToolbarContainer())
            {
                var menu = container.MenuStrip;
                menu.Dock = System.Windows.Forms.DockStyle.Top;
                container.Dock = System.Windows.Forms.DockStyle.Fill;
                form.Controls.Add(container);
                form.Controls.Add(menu);
                form.Show();
                container.TopToolStripPanel.Join(container.ToolbarStd, 0);
                for (int i = 0; i < 3; i++)
                {
                    container.SetMenuVisibility(false);
                    Assert.IsFalse(menu.Visible);
                    var layout = container.CaptureLayout();
                    container.SetMenuVisibility(true);
                    container.RestoreLayout(layout);
                    Assert.IsFalse(menu.Visible);
                    container.SetMenuVisibility(true);
                    Assert.IsTrue(menu.Visible);
                    Assert.AreSame(form, menu.Parent);
                    Assert.IsTrue(menu.Bottom <= container.Top);
                }
                container.SetMenuVisibility(false);
                container.SetMenuSuppressed(true);
                container.SetMenuSuppressed(false);
                Assert.IsFalse(menu.Visible);
                container.SetMenuVisibility(true);
                container.SetMenuSuppressed(true);
                Assert.IsFalse(menu.Visible);
                container.SetMenuSuppressed(false);
                Assert.IsTrue(menu.Visible);
            }
        }

        private static Terminals.Forms.Controls.ToolStripContainer CreateToolbarContainer()
        {
            var container = new Terminals.Forms.Controls.ToolStripContainer();
            container.ToolbarStd = new System.Windows.Forms.ToolStrip { Name = "Standard" };
            container.FavoriteToolBar = new System.Windows.Forms.ToolStrip { Name = "Favorites" };
            container.SpecialCommandsToolStrip = new System.Windows.Forms.ToolStrip { Name = "Shortcuts" };
            container.MenuStrip = new System.Windows.Forms.MenuStrip { Name = "Menu" };
            container.MenubarMenuItem = new System.Windows.Forms.ToolStripMenuItem { Checked = true };
            container.TsRemoteToolbar = new System.Windows.Forms.ToolStrip { Name = "Remote" };
            container.StandardToolbarToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            container.ToolStripMenuItemShowHideFavoriteToolbar = new System.Windows.Forms.ToolStripMenuItem { Checked = true };
            container.ShortcutsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            container.TopToolStripPanel.Join(container.FavoriteToolBar, 0);
            return container;
        }

        private static void SaveSampleSettings()
        {
            var newSettings = new ToolStripSettings();
            newSettings.Add(IRELEVANT_KEY, new ToolStripSetting() {Left = IRELEVANT_LEFT});
            newSettings.Save();
        }
    }
}
