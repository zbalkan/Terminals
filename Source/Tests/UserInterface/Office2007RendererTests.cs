using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Forms.Rendering;

namespace Tests.UserInterface
{
    [TestClass]
    public class Office2007RendererTests
    {
        [STATestMethod]
        public void AllThemesUseMatchingForegroundsAndLightPopupSurfaces()
        {
            foreach (RenderColors theme in Enum.GetValues(typeof(RenderColors)))
            {
                var renderer = Office2007Renderer.GetRenderer(theme);
                using (var menu = new MenuStrip())
                using (var strip = new ToolStrip())
                using (var popup = new ContextMenuStrip())
                {
                    var top = new ToolStripMenuItem("File");
                    var tab = new ToolStripButton("Connection") { Checked = true };
                    var item = new ToolStripMenuItem("Open");
                    menu.Items.Add(top);
                    strip.Items.Add(tab);
                    popup.Items.Add(item);
                    Assert.AreEqual(renderer.Palette.ChromeForeground, renderer.GetItemForeground(top));
                    Assert.AreEqual(renderer.Palette.Foreground, renderer.GetItemForeground(tab));
                    Assert.AreEqual(renderer.Palette.Foreground, renderer.GetItemForeground(item));
                    Assert.AreEqual(Color.White, renderer.Palette.ToolStripDropDownBackground);
                    item.Enabled = false;
                    Assert.AreEqual(renderer.Palette.DisabledForeground, renderer.GetItemForeground(item));
                }
            }
        }

        [STATestMethod]
        public void AllThemesDrawVisibleDropdownArrows()
        {
            foreach (RenderColors theme in Enum.GetValues(typeof(RenderColors)))
            {
                var renderer = Office2007Renderer.GetRenderer(theme);
                using (var strip = new ToolStrip())
                using (var bitmap = new Bitmap(24, 24))
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    var button = new ToolStripDropDownButton("Tabs");
                    strip.Items.Add(button);
                    Color background = renderer.Palette.ToolStripGradientBegin;
                    graphics.Clear(background);
                    renderer.DrawArrow(new ToolStripArrowRenderEventArgs(graphics, button,
                        new Rectangle(4, 4, 16, 16), background, ArrowDirection.Down));
                    bool painted = false;
                    for (int y = 0; y < bitmap.Height; y++)
                        for (int x = 0; x < bitmap.Width; x++)
                            painted |= bitmap.GetPixel(x, y).ToArgb() != background.ToArgb();
                    Assert.IsTrue(painted, theme.ToString());
                }
            }
        }

        [TestMethod]
        public void PalettesRemainIndependent()
        {
            var black = Office2007Renderer.GetRenderer(RenderColors.Black).Palette;
            var blue = Office2007Renderer.GetRenderer(RenderColors.Blue).Palette;
            var silver = Office2007Renderer.GetRenderer(RenderColors.Silver).Palette;
            Assert.AreNotEqual(black.Workspace, blue.Workspace);
            Assert.AreNotEqual(blue.Workspace, silver.Workspace);
            Assert.AreEqual(Color.White, black.ChromeForeground);
            Assert.AreEqual(Color.FromArgb(21, 66, 139), blue.Foreground);
        }
    }
}
