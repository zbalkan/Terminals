using System;
using System.Drawing;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Wizard;

namespace Tests
{
    [TestClass]
    public class ExecutableIconsTests
    {
        [TestMethod]
        public void MissingFileHasNoIcons()
        {
            Assert.IsNull(ExecutableIcons.LoadSmall(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".exe")));
        }

        [TestMethod]
        public void ExtractedIconsRemainUsableAfterNativeHandlesAreReleased()
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Icon[] icons = ExecutableIcons.LoadSmall(explorer);
            Assert.IsNotNull(icons);
            try
            {
                Assert.IsTrue(icons.Length > 0);
                foreach (Icon icon in icons)
                    using (Bitmap bitmap = icon.ToBitmap())
                        Assert.IsTrue(bitmap.Width > 0 && bitmap.Height > 0);
            }
            finally
            {
                foreach (Icon icon in icons) icon.Dispose();
            }
        }
    }
}
