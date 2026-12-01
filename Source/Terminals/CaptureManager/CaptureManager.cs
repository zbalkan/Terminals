using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.CaptureManager
{
    internal static class CaptureManager
    {
        private static readonly Settings settings = Settings.Instance;

        public static string CaptureRoot
        {
            get
            {
                return settings.CaptureRoot;
            }
        }

        public static Captures LoadCaptures(string path)
        {
            var captures = new Captures();
            var dir = new DirectoryInfo(path);

            foreach (FileInfo cap in GetFiles(dir))
            {
                var newCap = new Capture(cap.FullName);
                captures.Add(newCap);
            }

            return captures;
        }

        private static FileInfo[] GetFiles(DirectoryInfo dir)
        {
            return Array.FindAll(dir.GetFiles("*.png"), file => (file.Attributes & FileAttributes.ReparsePoint) == 0);
        }

        internal static void PerformScreenCapture(Control control, IFavorite favorite)
        {
            bool saveToFolder = settings.EnableCaptureToFolder;
            bool saveToClipboard = settings.EnableCaptureToClipboard;
            if (!saveToFolder && !saveToClipboard)
                return;

            try
            {
                using (Bitmap bitmap = ScreenCapture.CaptureControl(control))
                {
                    if (saveToFolder)
                    {
                        try
                        {
                            string name = ResolveFileName(favorite);
                            SaveCapture(bitmap, CaptureRoot, name);
                        }
                        catch (Exception exception)
                        {
                            ReportCaptureFailure(exception);
                        }
                    }

                    if (saveToClipboard)
                        Clipboard.SetImage(bitmap);
                }
            }
            catch (Exception exception)
            {
                ReportCaptureFailure(exception);
            }
        }

        internal static void SaveCapture(Bitmap bitmap, string root, string prefix)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars())
                prefix = prefix.Replace(invalid, '_');
            string filename = prefix + DateTime.Now.ToString("yyyy_MM_dd_HH_mm_ss_fffffff") + "-" + Guid.NewGuid().ToString("N") + ".png";
            string path = Path.Combine(root, filename);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                try { bitmap.Save(stream, ImageFormat.Png); }
                catch
                {
                    stream.Dispose();
                    File.Delete(path);
                    throw;
                }
            }
        }

        internal static string RequireContainedPath(string root, string path)
        {
            string canonicalRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string canonicalPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!canonicalPath.StartsWith(canonicalRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Path must be inside the capture root.");
            string current = canonicalPath;
            while (!string.Equals(current, canonicalRoot, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Capture paths must not traverse reparse points.");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                current = Path.GetDirectoryName(current);
            }
            return canonicalPath;
        }

        internal static void RequireContainedCapture(string root, string path)
        {
            RequireContainedPath(root, path);
            RequireContainedPath(root, path + ".comments");
        }

        internal static string ResolveNewFolder(string root, string parent, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".") || name.EndsWith(" "))
                throw new ArgumentException("Enter a single valid folder name.");
            return RequireContainedPath(root, Path.Combine(parent, name));
        }

        private static void ReportCaptureFailure(Exception exception)
        {
            Logging.Error("Screen capture failed", exception);
            MessageBox.Show(exception.Message, "Capture failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static string ResolveFileName(IFavorite favorite)
        {
            if (favorite != null && !string.IsNullOrEmpty(favorite.Name))
                return favorite.Name + "-";

            return string.Empty;
        }

        public static List<DirectoryInfo> LoadCaptureFolder(string path)
        {
            DirectoryInfo dir = new DirectoryInfo(path);
            return new List<DirectoryInfo>(Array.FindAll(dir.GetDirectories(), folder => (folder.Attributes & FileAttributes.ReparsePoint) == 0));
        }

        internal static void EnsureRoot()
        {
            try
            {
                TryEnsureRoot();
            }
            catch (Exception exception)
            {
                string logMessage = String.Format("Capture root could not be created, set it to the default value : {0}", CaptureRoot);
                Logging.Error(logMessage, exception);
            }
        }

        private static void TryEnsureRoot()
        {
            string root = CaptureRoot;
            if (Directory.Exists(root))
                return;

            Logging.Info(String.Format("Capture root folder does not exist:{0}. Lets try to create it now.", root));
            Directory.CreateDirectory(root);
        }
    }
}
