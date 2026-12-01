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

        [TestMethod]
        public void CaptureMove_SamePathAndDestinationCollisionPreserveFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "TerminalsCaptureMove-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string source = Path.Combine(root, "source.png");
                string destination = Path.Combine(root, "destination.png");
                File.WriteAllText(source, "source image");
                File.WriteAllText(source + ".comments", "source comments");
                File.WriteAllText(destination, "destination image");
                using (var capture = new Terminals.CaptureManager.Capture(source))
                {
                    capture.Move(source);
                    Assert.AreEqual("source image", File.ReadAllText(source));
                    capture.Move(destination);
                    Assert.AreEqual("source image", File.ReadAllText(source));
                    Assert.AreEqual("destination image", File.ReadAllText(destination));
                    Assert.AreEqual("source comments", File.ReadAllText(source + ".comments"));
                    File.Delete(destination);
                    capture.Move(destination);
                    Assert.AreEqual(destination, capture.FilePath);
                    Assert.IsFalse(File.Exists(source));
                    Assert.AreEqual("source image", File.ReadAllText(destination));
                    Assert.AreEqual("source comments", File.ReadAllText(destination + ".comments"));
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void CaptureFolder_RejectsTraversalAndRootedNames()
        {
            string root = Path.Combine(Path.GetTempPath(), "CaptureRoot");
            Assert.ThrowsExactly<System.ArgumentException>(() => CaptureManager.ResolveNewFolder(root, root, ".."));
            Assert.ThrowsExactly<System.ArgumentException>(() => CaptureManager.ResolveNewFolder(root, root, Path.GetTempPath()));
            Assert.AreEqual(Path.Combine(root, "child"), CaptureManager.ResolveNewFolder(root, root, "child"));
        }

        [TestMethod]
        public void CaptureSave_RepeatedCapturesPreserveBothFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                using (var bitmap = new System.Drawing.Bitmap(2, 2))
                {
                    CaptureManager.SaveCapture(bitmap, root, "test:");
                    CaptureManager.SaveCapture(bitmap, root, "test:");
                }
                Assert.AreEqual(2, Directory.GetFiles(root, "*.png").Length);
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public void CaptureThumbnail_DoesNotLockOriginalFile()
        {
            string path = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (var bitmap = new System.Drawing.Bitmap(32, 32))
                    bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                using (var capture = new Terminals.CaptureManager.Capture(path))
                using (var thumbnail = capture.CreateThumbnail(new System.Drawing.Size(8, 8)))
                {
                    Assert.AreEqual(8, thumbnail.Width);
                    File.Delete(path);
                    Assert.IsFalse(File.Exists(path));
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void CaptureComments_UnassignedPreservedAndExplicitClearRemoves()
        {
            string path = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N") + ".png");
            string sidecar = path + ".comments";
            try
            {
                File.WriteAllText(sidecar, "original");
                using (var capture = new Terminals.CaptureManager.Capture(path))
                {
                    capture.Save();
                    Assert.AreEqual("original", File.ReadAllText(sidecar));
                    capture.Comments = "replacement";
                    capture.Save();
                    Assert.AreEqual("replacement", File.ReadAllText(sidecar));
                    capture.Comments = null;
                    capture.Save();
                    Assert.IsFalse(File.Exists(sidecar));
                }
            }
            finally { File.Delete(sidecar); }
        }

        [TestMethod]
        public void CaptureComments_LockedReplacementPreservesOriginal()
        {
            string root = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "capture.png");
            string sidecar = path + ".comments";
            try
            {
                File.WriteAllText(sidecar, "original");
                using (var capture = new Terminals.CaptureManager.Capture(path))
                using (var locked = new FileStream(sidecar, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    capture.Comments = "replacement";
                    Assert.ThrowsExactly<IOException>(() => capture.Save());
                    Assert.AreEqual("original", File.ReadAllText(sidecar));
                    Assert.AreEqual(0, Directory.GetFiles(root, "*.tmp").Length);
                }
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public void CaptureContainment_RejectsRootAndSibling()
        {
            string root = Path.Combine(Path.GetTempPath(), "CaptureRoot");
            Assert.ThrowsExactly<IOException>(() => CaptureManager.RequireContainedPath(root, root));
            Assert.ThrowsExactly<IOException>(() => CaptureManager.RequireContainedPath(root, root + "-sibling"));
            Assert.ThrowsExactly<IOException>(() => CaptureManager.RequireContainedPath(root, Path.Combine(root, "..", "outside")));
        }

        [TestMethod]
        public void CaptureContainment_RejectsJunctionAndSidecar()
        {
            string lab = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            string root = Path.Combine(lab, "root");
            string outside = Path.Combine(lab, "outside");
            string junction = Path.Combine(root, "linked");
            string capture = Path.Combine(root, "capture.png");
            string sidecar = capture + ".comments";
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(outside);
            try
            {
                File.WriteAllText(Path.Combine(outside, "sentinel.txt"), "preserve");
                CreateJunction(junction, outside);
                CreateJunction(sidecar, outside);
                Assert.ThrowsExactly<IOException>(() => CaptureManager.RequireContainedPath(root, Path.Combine(junction, "sentinel.txt")));
                Assert.ThrowsExactly<IOException>(() => CaptureManager.RequireContainedCapture(root, capture));
                Assert.AreEqual(0, CaptureManager.LoadCaptureFolder(root).Count);
                Assert.AreEqual("preserve", File.ReadAllText(Path.Combine(outside, "sentinel.txt")));
            }
            finally
            {
                if (Directory.Exists(junction)) Directory.Delete(junction, false);
                if (Directory.Exists(sidecar)) Directory.Delete(sidecar, false);
                Directory.Delete(lab, true);
            }
        }

        private static void CreateJunction(string link, string target)
        {
            var info = new System.Diagnostics.ProcessStartInfo("cmd.exe",
                "/d /c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var process = System.Diagnostics.Process.Start(info))
            {
                Assert.IsTrue(process.WaitForExit(10000), "Junction creation timed out.");
                Assert.AreEqual(0, process.ExitCode, "Junction creation failed.");
            }
            Assert.IsTrue((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
        }

        [STATestMethod]
        public void CaptureGallery_CorruptImageDoesNotHideValidCapture()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            var settings = Settings.Instance;
            string previousRoot = settings.CaptureRoot;
            string root = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                settings.CaptureRoot = root;
                File.WriteAllText(Path.Combine(root, "a-corrupt.png"), "not an image");
                string valid = Path.Combine(root, "b-valid.png");
                using (var bitmap = new System.Drawing.Bitmap(16, 16))
                    bitmap.Save(valid, System.Drawing.Imaging.ImageFormat.Png);
                using (var gallery = new CaptureManagerLayout())
                {
                    var load = typeof(CaptureManagerLayout).GetMethod("LoadRoot",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.IsNotNull(load);
                    load.Invoke(gallery, null);
                    var list = (System.Windows.Forms.ListView)gallery.Controls.Find("listViewFiles", true)[0];
                    Assert.AreEqual(1, list.Items.Count);
                    Assert.AreEqual("b-valid.png", list.Items[0].Text);
                    File.Delete(valid);
                    Assert.IsFalse(File.Exists(valid));
                }
            }
            finally
            {
                settings.CaptureRoot = previousRoot;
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
