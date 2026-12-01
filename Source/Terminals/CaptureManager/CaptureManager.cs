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
            try
            {
                return dir.GetFiles("*.png");
            }
            catch (Exception)
            {
                return new FileInfo[0];
            }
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
                            string formattedDate = DateTime.Now.ToString("yyyy_MM_dd_hh_mm_ss");
                            string filename = String.Format("{0}{1}.png", name, formattedDate);
                            bitmap.Save(Path.Combine(CaptureRoot, filename), ImageFormat.Png);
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
            if (!Directory.Exists(path))
                return new List<DirectoryInfo>();

            DirectoryInfo dir = new DirectoryInfo(path);
            return new List<DirectoryInfo>(dir.GetDirectories());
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
