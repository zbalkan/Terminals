/********************************************************************/
/*  Office 2007 Renderer Project                                    */
/*                                                                  */
/*  Use the Office2007Renderer class as a custom renderer by        */
/*  providing it to the ToolStripManager.Renderer property. Then    */
/*  all tool strips, menu strips, status strips etc will be drawn   */
/*  using the Office 2007 style renderer in your application.       */
/*                                                                  */
/*   Author: Phil Wright                                            */
/*  Website: www.componentfactory.com                               */
/*  Contact: phil.wright@componentfactory.com                       */
/********************************************************************/

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Terminals.Forms.Rendering
{
    public enum RenderColors { Black, Blue, Silver }

    // One colour table supplies all native professional rendering and application surfaces.
    public sealed class Office2007Palette : ProfessionalColorTable
    {
        private readonly Color chrome, top, bottom, border, foreground, workspace, chromeText;
        private static Color C(int rgb) { return Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255); }

        public Office2007Palette(RenderColors theme)
        {
            switch (theme)
            {
                case RenderColors.Black:
                    chrome = C(0x45474C); top = C(0xE2E4E6); bottom = C(0xA7ADB4);
                    border = C(0x777C84); foreground = C(0x303238); workspace = C(0xD4D7DC);
                    chromeText = Color.White; break;
                case RenderColors.Blue:
                    chrome = C(0xBFDBFF); top = C(0xE3EFFF); bottom = C(0x98BAE6);
                    border = C(0x6F9DD9); foreground = C(0x15428B); workspace = C(0xE4EFFB);
                    chromeText = foreground; break;
                case RenderColors.Silver:
                    chrome = C(0xC4C6CE); top = C(0xF2F3F6); bottom = C(0xB5B8C2);
                    border = C(0x969BA6); foreground = C(0x343842); workspace = C(0xE8E9ED);
                    chromeText = foreground; break;
                default: throw new ArgumentOutOfRangeException(nameof(theme));
            }
            UseSystemColors = false;
        }

        public Color Workspace { get { return workspace; } }
        public Color PanelBackground { get { return top; } }
        public Color Foreground { get { return foreground; } }
        public Color ChromeForeground { get { return chromeText; } }
        public Color Border { get { return border; } }
        public Color TabSelected { get { return Color.White; } }
        public Color TabNormal { get { return bottom; } }
        public Color DisabledForeground { get { return C(0x62666D); } }
        public override Color MenuStripGradientBegin { get { return chrome; } }
        public override Color MenuStripGradientEnd { get { return chrome; } }
        public override Color ToolStripPanelGradientBegin { get { return chrome; } }
        public override Color ToolStripPanelGradientEnd { get { return chrome; } }
        public override Color RaftingContainerGradientBegin { get { return chrome; } }
        public override Color RaftingContainerGradientEnd { get { return chrome; } }
        public override Color ToolStripGradientBegin { get { return top; } }
        public override Color ToolStripGradientMiddle { get { return top; } }
        public override Color ToolStripGradientEnd { get { return bottom; } }
        public override Color ToolStripContentPanelGradientBegin { get { return workspace; } }
        public override Color ToolStripContentPanelGradientEnd { get { return workspace; } }
        public override Color StatusStripGradientBegin { get { return top; } }
        public override Color StatusStripGradientEnd { get { return bottom; } }
        public override Color ToolStripBorder { get { return border; } }
        public override Color MenuBorder { get { return border; } }
        public override Color SeparatorDark { get { return border; } }
        public override Color SeparatorLight { get { return Color.White; } }
        public override Color GripDark { get { return border; } }
        public override Color GripLight { get { return Color.White; } }
        public override Color ToolStripDropDownBackground { get { return Color.White; } }
        public override Color ImageMarginGradientBegin { get { return top; } }
        public override Color ImageMarginGradientMiddle { get { return top; } }
        public override Color ImageMarginGradientEnd { get { return bottom; } }
        public override Color OverflowButtonGradientBegin { get { return top; } }
        public override Color OverflowButtonGradientMiddle { get { return top; } }
        public override Color OverflowButtonGradientEnd { get { return bottom; } }
        public override Color ButtonSelectedGradientBegin { get { return C(0xFFF9E3); } }
        public override Color ButtonSelectedGradientMiddle { get { return C(0xFFE1AC); } }
        public override Color ButtonSelectedGradientEnd { get { return C(0xFFCB88); } }
        public override Color ButtonPressedGradientBegin { get { return C(0xFFE1AC); } }
        public override Color ButtonPressedGradientMiddle { get { return C(0xFBC46C); } }
        public override Color ButtonPressedGradientEnd { get { return C(0xFFD086); } }
        public override Color ButtonCheckedGradientBegin { get { return ButtonSelectedGradientBegin; } }
        public override Color ButtonCheckedGradientMiddle { get { return ButtonSelectedGradientMiddle; } }
        public override Color ButtonCheckedGradientEnd { get { return ButtonSelectedGradientEnd; } }
        public override Color ButtonSelectedBorder { get { return C(0xB58136); } }
        public override Color ButtonPressedBorder { get { return ButtonSelectedBorder; } }
        public override Color MenuItemSelected { get { return ButtonSelectedGradientMiddle; } }
        public override Color MenuItemSelectedGradientBegin { get { return ButtonSelectedGradientBegin; } }
        public override Color MenuItemSelectedGradientEnd { get { return ButtonSelectedGradientEnd; } }
        public override Color MenuItemBorder { get { return ButtonSelectedBorder; } }
        public override Color MenuItemPressedGradientBegin { get { return top; } }
        public override Color MenuItemPressedGradientMiddle { get { return top; } }
        public override Color MenuItemPressedGradientEnd { get { return bottom; } }
        public override Color CheckBackground { get { return ButtonSelectedGradientMiddle; } }
    }

    public class Office2007Renderer : ToolStripProfessionalRenderer
    {
        public Office2007Palette Palette { get; }
        private Office2007Renderer(Office2007Palette palette) : base(palette) { Palette = palette; }
        public static Office2007Renderer GetRenderer(RenderColors theme)
        {
            return new Office2007Renderer(new Office2007Palette(theme));
        }

        public Color GetItemForeground(ToolStripItem item)
        {
            var strip = item.GetCurrentParent() ?? item.Owner;
            bool idleMenu = strip is MenuStrip && !item.Selected && !item.Pressed;
            if (!item.Enabled)
                return idleMenu ? Blend(Palette.ChromeForeground, Palette.MenuStripGradientBegin) : Palette.DisabledForeground;
            return idleMenu ? Palette.ChromeForeground : Palette.Foreground;
        }

        private static Color Blend(Color a, Color b)
        {
            return Color.FromArgb((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = GetItemForeground(e.Item);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = GetItemForeground(e.Item);
            base.OnRenderArrow(e);
        }
    }
}
