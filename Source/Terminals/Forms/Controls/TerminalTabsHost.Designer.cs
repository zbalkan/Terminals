using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Terminals
{
    internal sealed partial class TerminalTabsHost
    {
        private IContainer components;
        private Panel content;
        private ToolStrip headers;
        private ToolStripButton closeButton;
        private ToolStripDropDownButton menuButton;
        private ContextMenuStrip tabsMenu;
        private Timer revealTimer;

        private void InitializeComponent()
        {
            this.components = new Container();
            this.content = new Panel { Dock = DockStyle.Fill };
            this.headers = new ToolStrip
            {
                Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden,
                RenderMode = ToolStripRenderMode.ManagerRenderMode,
                CanOverflow = true, AllowDrop = true, ShowItemToolTips = false, Font = this.Font
            };
            this.tabsMenu = new ContextMenuStrip(this.components);
            this.menuButton = new ToolStripDropDownButton("…")
            {
                Alignment = ToolStripItemAlignment.Right, Overflow = ToolStripItemOverflow.Never,
                DropDown = this.tabsMenu, AccessibleName = "All tabs",
                DisplayStyle = ToolStripItemDisplayStyle.Text
            };
            this.closeButton = new ToolStripButton("×")
            {
                Alignment = ToolStripItemAlignment.Right, Overflow = ToolStripItemOverflow.Never,
                AccessibleName = "Close selected tab", DisplayStyle = ToolStripItemDisplayStyle.Text
            };
            this.closeButton.Click += (sender, args) => this.CloseTab(this.SelectedItem);
            this.menuButton.DropDownOpening += (sender, args) => this.RebuildTabsMenu();
            this.headers.Items.Add(this.closeButton);
            this.headers.Items.Add(this.menuButton);
            this.headers.QueryContinueDrag += this.HeadersQueryContinueDrag;
            this.headers.GiveFeedback += this.HeadersGiveFeedback;
            this.headers.DragEnter += this.HeadersDragOver;
            this.headers.DragOver += this.HeadersDragOver;
            this.headers.DragDrop += this.HeadersDragDrop;
            this.headers.MouseClick += this.HeadersMouseClick;
            this.headers.MouseMove += this.HeaderMouseMove;
            this.headers.MouseUp += (sender, args) => this.pressedTab = null;
            this.headers.DoubleClick += (sender, args) => this.OnDoubleClick(args);
            this.revealTimer = new Timer(this.components) { Interval = 200 };
            this.revealTimer.Tick += this.RevealTimerTick;
            this.Controls.Add(this.content);
            this.Controls.Add(this.headers);
            this.Size = new Size(350, 200);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.ReleaseTabOwnership();
                this.components?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
