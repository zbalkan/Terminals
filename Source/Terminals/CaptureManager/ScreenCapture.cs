using System;
using System.Drawing;
using System.Windows.Forms;

namespace Terminals
{
    internal static class ScreenCapture
    {
        // Capture visible desktop pixels, preserving the existing CopyFromScreen
        // behavior. The caller owns the returned bitmap.
        internal static Bitmap CaptureControl(Control window)
        {
            Rectangle bounds = window.RectangleToScreen(window.DisplayRectangle);
            Bitmap image = null;
            try
            {
                using (Graphics graphics = window.CreateGraphics())
                {
                    image = new Bitmap(bounds.Width, bounds.Height, graphics);
                    using (Graphics target = Graphics.FromImage(image))
                    {
                        target.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                    }
                }
                return image;
            }
            catch
            {
                if (image != null)
                    image.Dispose();
                throw;
            }
        }
    }
}
