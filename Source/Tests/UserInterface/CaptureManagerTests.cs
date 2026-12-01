using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals.CaptureManager;
using Terminals.Configuration;
using Terminals.Data;
using Tests.FilePersisted;

namespace Tests.UserInterface
{
    [TestClass]
    public class CaptureManagerTests
    {
        public TestContext TestContext { get; set; }

        [STATestMethod]
        public void NoTab_PerformScreenCapture_TakesScreenShot()
        {
            this.ConfigureSettings();
            var expectedFiles = this.GetFilesCountInCaptureDirectory() + 1;
            using (var tabControl = new Terminals.TerminalTabsHost())
            {
                IFavorite favorite = new Mock<IFavorite>().Object;
                CaptureManager.PerformScreenCapture(tabControl, favorite);
            }
            var actualFiles = this.GetFilesCountInCaptureDirectory();
            Assert.AreEqual(expectedFiles, actualFiles, "Screen capture should create new file in capture direcotry.");
        }

        [STATestMethod]
        public void CaptureOptions_LoadAndSave_PreserveAutoSwitchAndDestination()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            var settings = Settings.Instance;
            var oldAutoSwitch = settings.AutoSwitchOnCapture;
            var oldFolder = settings.EnableCaptureToFolder;
            var oldClipboard = settings.EnableCaptureToClipboard;
            var oldRoot = settings.CaptureRoot;
            try
            {
                settings.EnableCaptureToFolder = true;
                settings.EnableCaptureToClipboard = false;
                settings.AutoSwitchOnCapture = false;
                using (var panel = new Terminals.Forms.CaptureOptionPanel())
                {
                    panel.LoadSettings();
                    var autoSwitch = (System.Windows.Forms.CheckBox)panel.Controls.Find("chkAutoSwitchToCaptureCheckbox", true)[0];
                    var folder = (System.Windows.Forms.CheckBox)panel.Controls.Find("chkEnableCaptureToFolder", true)[0];
                    var clipboard = (System.Windows.Forms.CheckBox)panel.Controls.Find("chkEnableCaptureToClipboard", true)[0];
                    Assert.IsTrue(autoSwitch.Enabled);
                    Assert.IsFalse(autoSwitch.Checked);
                    Assert.IsTrue(folder.Checked);
                    Assert.IsFalse(clipboard.Checked);
                    panel.SaveSettings();
                    Assert.IsFalse(settings.AutoSwitchOnCapture);
                    Assert.IsTrue(settings.EnabledCaptureToFolderAndClipBoard);
                    autoSwitch.Checked = true;
                    folder.Checked = false;
                    clipboard.Checked = true;
                    panel.SaveSettings();
                    Assert.IsTrue(settings.AutoSwitchOnCapture);
                    Assert.IsTrue(settings.EnabledCaptureToFolderAndClipBoard);
                    clipboard.Checked = false;
                    panel.SaveSettings();
                    Assert.IsFalse(settings.EnabledCaptureToFolderAndClipBoard);
                }
            }
            finally
            {
                settings.AutoSwitchOnCapture = oldAutoSwitch;
                settings.EnableCaptureToFolder = oldFolder;
                settings.EnableCaptureToClipboard = oldClipboard;
                settings.CaptureRoot = oldRoot;
            }
        }

        [TestMethod]
        public void CaptureGallery_SameFilenameInDifferentFoldersUsesOriginalFile()
        {
            string root = Path.Combine(Path.GetTempPath(), "TerminalsCapture-" + System.Guid.NewGuid().ToString("N"));
            string first = Path.Combine(root, "first");
            string second = Path.Combine(root, "second");
            Directory.CreateDirectory(first);
            Directory.CreateDirectory(second);
            try
            {
                string one = Path.Combine(first, "capture.png");
                string two = Path.Combine(second, "capture.png");
                using (var bitmap = new System.Drawing.Bitmap(2, 2))
                {
                    bitmap.SetPixel(0, 0, System.Drawing.Color.Red);
                    bitmap.Save(one, System.Drawing.Imaging.ImageFormat.Png);
                    bitmap.SetPixel(0, 0, System.Drawing.Color.Blue);
                    bitmap.Save(two, System.Drawing.Imaging.ImageFormat.Png);
                }
                File.WriteAllText(one + ".comments", "first");
                File.WriteAllText(two + ".comments", "second");
                using (var left = new Terminals.CaptureManager.Capture(one))
                using (var right = new Terminals.CaptureManager.Capture(two))
                {
                    Assert.AreEqual(System.Drawing.Color.Red.ToArgb(), ((System.Drawing.Bitmap)left.Image).GetPixel(0, 0).ToArgb());
                    Assert.AreEqual(System.Drawing.Color.Blue.ToArgb(), ((System.Drawing.Bitmap)right.Image).GetPixel(0, 0).ToArgb());
                    Assert.AreEqual("first", left.Comments);
                    Assert.AreEqual("second", right.Comments);
                    // The gallery does not retain locks on the original files.
                    File.Delete(one);
                    File.Delete(two);
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private void ConfigureSettings()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            var settings = Settings.Instance;
            settings.CaptureRoot = this.TestContext.DeploymentDirectory;
            settings.EnableCaptureToFolder = true;
        }

        private int GetFilesCountInCaptureDirectory()
        {
            return Directory.GetFiles(this.TestContext.DeploymentDirectory).Length;
        }
    }
}
