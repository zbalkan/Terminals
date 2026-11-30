using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Terminals
{
    internal sealed class TerminalTabEventArgs : EventArgs
    {
        internal TerminalTabEventArgs(TerminalTabControlItem item) { this.Item = item; }
        internal TerminalTabControlItem Item { get; }
    }

    internal sealed class TerminalTabClosingEventArgs : CancelEventArgs
    {
        internal TerminalTabClosingEventArgs(TerminalTabControlItem item) { this.Item = item; }
        internal TerminalTabControlItem Item { get; }
    }

    /// <summary>
    /// Hosts existing connection panels independently of the native tab command strip.
    /// </summary>
    internal sealed partial class TerminalTabsHost : Panel
    {
        private readonly List<TerminalTabControlItem> tabs = new List<TerminalTabControlItem>();
        private readonly Dictionary<TerminalTabControlItem, ToolStripButton> buttons =
            new Dictionary<TerminalTabControlItem, ToolStripButton>();
        private readonly HashSet<TerminalTabControlItem> confirming = new HashSet<TerminalTabControlItem>();
        private readonly IReadOnlyList<TerminalTabControlItem> readOnlyTabs;
        private TerminalTabControlItem selectedItem;
        private TerminalTabControlItem pressedTab;
        private TerminalTabControlItem draggingTab;
        private Point pressedAt;
        private bool dragCancelled;
        private bool showTabs = true;
        private bool autoHideHeaders;

        internal TerminalTabsHost()
        {
            this.readOnlyTabs = this.tabs.AsReadOnly();
            this.InitializeComponent();
            this.UpdateSelection();
        }

        internal event EventHandler<TerminalTabEventArgs> SelectionChanged;
        internal event EventHandler<TerminalTabClosingEventArgs> TabClosing;
        internal event EventHandler<TerminalTabEventArgs> TabClosed;
        internal event EventHandler<TerminalTabEventArgs> DetachRequested;
        internal event EventHandler MenuItemsLoaded;

        internal IReadOnlyList<TerminalTabControlItem> Items { get { return this.readOnlyTabs; } }
        internal ContextMenuStrip Menu { get { return this.tabsMenu; } }
        internal bool MenuOpen { get { return this.tabsMenu.Visible || this.headers.OverflowButton.DropDown.Visible; } }

        internal TerminalTabControlItem SelectedItem
        {
            get { return this.selectedItem; }
            set
            {
                if (value != null && value.OwnerHost != this)
                    throw new ArgumentException("The tab does not belong to this window.", nameof(value));
                this.SetSelection(value ?? this.tabs.FirstOrDefault());
            }
        }

        internal bool ShowTabs
        {
            get { return this.showTabs; }
            set { this.showTabs = value; this.headers.Visible = value; }
        }

        internal bool ShowToolTipOnTitle
        {
            get { return this.headers.ShowItemToolTips; }
            set { this.headers.ShowItemToolTips = value; }
        }

        internal bool AutoHideHeaders
        {
            get { return this.autoHideHeaders; }
            set
            {
                this.autoHideHeaders = value;
                this.ShowTabs = !value;
                this.revealTimer.Enabled = value;
            }
        }

        internal void AddTab(TerminalTabControlItem tab)
        {
            if (tab == null) throw new ArgumentNullException(nameof(tab));
            if (tab.IsDisposed || tab.Disposing) throw new ObjectDisposedException(nameof(tab));
            if (tab.OwnerHost == this) return;
            if (tab.OwnerHost != null) tab.OwnerHost.RemoveTab(tab);
            if (tab.IsDisposed || tab.Disposing) throw new ObjectDisposedException(nameof(tab));

            var button = new ToolStripButton
            {
                Text = tab.Title, ToolTipText = tab.ToolTipText, AutoToolTip = false,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Overflow = ToolStripItemOverflow.AsNeeded, Tag = tab, DoubleClickEnabled = true
            };
            button.Click += (sender, args) => { if (tab.OwnerHost == this) this.SelectedItem = tab; };
            button.DoubleClick += (sender, args) => this.OnDoubleClick(args);
            button.MouseDown += this.HeaderMouseDown;
            button.MouseMove += this.HeaderMouseMove;
            button.MouseUp += this.HeaderMouseUp;
            this.tabs.Add(tab);
            this.buttons.Add(tab, button);
            this.headers.Items.Insert(this.tabs.Count - 1, button);
            tab.OwnerHost = this;
            tab.TextChanged += this.TabHeaderChanged;
            tab.HeaderChanged += this.TabHeaderChanged;
            tab.Disposed += this.TabDisposed;
            tab.Dock = DockStyle.Fill;
            tab.Visible = false;
            this.content.Controls.Add(tab);
            if (tab.OwnerHost == this && this.selectedItem == null)
                this.SetSelection(tab);
            else
                this.UpdateSelection();
        }

        internal bool RemoveTab(TerminalTabControlItem tab)
        {
            int index = this.tabs.IndexOf(tab);
            if (index < 0) return false;
            this.tabs.RemoveAt(index);
            var button = this.buttons[tab];
            this.buttons.Remove(tab);
            this.headers.Items.Remove(button);
            button.Dispose();
            tab.TextChanged -= this.TabHeaderChanged;
            tab.HeaderChanged -= this.TabHeaderChanged;
            tab.Disposed -= this.TabDisposed;
            tab.OwnerHost = null;
            if (!tab.IsDisposed && !tab.Disposing) tab.Visible = false;
            this.content.Controls.Remove(tab);
            if (this.selectedItem == tab)
                this.SetSelection(this.tabs.Count == 0 ? null : this.tabs[Math.Min(this.tabs.Count - 1, Math.Max(0, index - 1))]);
            else
                this.UpdateSelection();
            return true;
        }

        internal bool CloseTab(TerminalTabControlItem tab)
        {
            if (tab == null || tab.OwnerHost != this || !tab.CanClose || !this.confirming.Add(tab))
                return false;
            try
            {
                var args = new TerminalTabClosingEventArgs(tab);
                this.TabClosing?.Invoke(this, args);
                // A modal confirmation can dispatch a disconnection or selection change.
                return !args.Cancel && tab.OwnerHost == this && tab.CanClose && this.ForceCloseTab(tab);
            }
            finally { this.confirming.Remove(tab); }
        }

        internal bool ForceCloseTab(TerminalTabControlItem tab)
        {
            if (!this.RemoveTab(tab)) return false;
            try { tab.Dispose(); }
            finally { this.TabClosed?.Invoke(this, new TerminalTabEventArgs(tab)); }
            return true;
        }

        internal void MoveTab(TerminalTabControlItem tab, int index)
        {
            int oldIndex = this.tabs.IndexOf(tab);
            if (oldIndex < 0 || index < 0 || index >= this.tabs.Count || index == oldIndex) return;
            this.tabs.RemoveAt(oldIndex);
            this.tabs.Insert(index, tab);
            var button = this.buttons[tab];
            this.headers.Items.Remove(button);
            this.headers.Items.Insert(index, button);
        }

        private void SetSelection(TerminalTabControlItem tab)
        {
            if (this.selectedItem == tab) return;
            this.selectedItem = tab;
            this.UpdateSelection();
            this.SelectionChanged?.Invoke(this, new TerminalTabEventArgs(this.selectedItem));
        }

        private void UpdateSelection()
        {
            foreach (var tab in this.tabs.ToArray())
            {
                if (tab.OwnerHost != this) continue;
                bool selected = tab == this.selectedItem;
                this.buttons[tab].Checked = selected;
                tab.Visible = selected;
                if (selected && tab.OwnerHost == this) tab.BringToFront();
            }
            this.closeButton.Enabled = this.selectedItem != null && this.selectedItem.CanClose;
        }

        private void TabHeaderChanged(object sender, EventArgs e)
        {
            var tab = (TerminalTabControlItem)sender;
            if (!this.buttons.TryGetValue(tab, out ToolStripButton button)) return;
            button.Text = tab.Title;
            button.ToolTipText = tab.ToolTipText;
            if (tab == this.selectedItem) this.closeButton.Enabled = tab.CanClose;
        }

        private void TabDisposed(object sender, EventArgs e)
        {
            if (!this.Disposing && !this.IsDisposed)
                this.RemoveTab((TerminalTabControlItem)sender);
        }

        internal void RebuildTabsMenu()
        {
            foreach (ToolStripItem old in this.tabsMenu.Items.Cast<ToolStripItem>().ToArray())
                old.Dispose();
            this.tabsMenu.Items.Clear();
            foreach (var tab in this.tabs.OrderBy(item => item.Title, StringComparer.CurrentCulture))
            {
                var item = new ToolStripMenuItem(tab.Title) { Tag = tab, Checked = tab == this.selectedItem };
                item.Click += (source, args) => { if (tab.OwnerHost == this) this.SelectedItem = tab; };
                this.tabsMenu.Items.Add(item);
            }
            this.MenuItemsLoaded?.Invoke(this, EventArgs.Empty);
        }

        private void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            var button = (ToolStripButton)sender;
            if (e.Button != MouseButtons.Left || button.Placement != ToolStripItemPlacement.Main) return;
            this.pressedTab = (TerminalTabControlItem)button.Tag;
            this.pressedAt = Control.MousePosition;
        }

        private void HeaderMouseUp(object sender, MouseEventArgs e)
        {
            var tab = (TerminalTabControlItem)((ToolStripButton)sender).Tag;
            this.pressedTab = null;
            if (tab.OwnerHost != this) return;
            if (e.Button == MouseButtons.Middle)
                this.CloseTab(tab);
            else if (e.Button == MouseButtons.Right)
            {
                this.SelectedItem = tab;
                Point point = this.PointToClient(Control.MousePosition);
                this.OnMouseClick(new MouseEventArgs(e.Button, e.Clicks, point.X, point.Y, e.Delta));
            }
        }

        private void HeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (this.pressedTab == null || e.Button != MouseButtons.Left || this.draggingTab != null)
                return;
            Size threshold = SystemInformation.DragSize;
            var bounds = new Rectangle(this.pressedAt.X - threshold.Width / 2,
                this.pressedAt.Y - threshold.Height / 2, threshold.Width, threshold.Height);
            if (bounds.Contains(Control.MousePosition)) return;

            var tab = this.pressedTab;
            this.pressedTab = null;
            this.draggingTab = tab;
            this.dragCancelled = false;
            try
            {
                var data = new DataObject("Terminals.ConnectionTab", "connection");
                var effect = this.headers.DoDragDrop(data, DragDropEffects.Move);
                if (!this.dragCancelled && effect == DragDropEffects.None && tab.OwnerHost == this
                    && !this.headers.RectangleToScreen(this.headers.ClientRectangle).Contains(Control.MousePosition))
                    this.DetachRequested?.Invoke(this, new TerminalTabEventArgs(tab));
            }
            finally { this.draggingTab = null; }
        }

        private void HeadersQueryContinueDrag(object sender, QueryContinueDragEventArgs e)
        {
            if (e.EscapePressed) this.dragCancelled = true;
        }

        private void HeadersGiveFeedback(object sender, GiveFeedbackEventArgs e)
        {
            if (this.draggingTab != null && e.Effect == DragDropEffects.None)
            {
                e.UseDefaultCursors = false;
                Cursor.Current = Cursors.SizeAll;
            }
        }

        private void HeadersDragOver(object sender, DragEventArgs e)
        {
            e.Effect = this.draggingTab != null && this.draggingTab.OwnerHost == this
                && e.Data.GetDataPresent("Terminals.ConnectionTab") ? DragDropEffects.Move : DragDropEffects.None;
        }

        private void HeadersDragDrop(object sender, DragEventArgs e)
        {
            if (this.draggingTab == null || this.draggingTab.OwnerHost != this
                || !e.Data.GetDataPresent("Terminals.ConnectionTab")) return;
            Point point = this.headers.PointToClient(new Point(e.X, e.Y));
            var target = this.headers.GetItemAt(point)?.Tag as TerminalTabControlItem;
            if (target != null) this.MoveTab(this.draggingTab, this.tabs.IndexOf(target));
        }

        private void HeadersMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && this.headers.GetItemAt(e.Location) == null)
            {
                Point point = this.PointToClient(this.headers.PointToScreen(e.Location));
                this.OnMouseClick(new MouseEventArgs(e.Button, e.Clicks, point.X, point.Y, e.Delta));
            }
        }

        private void RevealTimerTick(object sender, EventArgs e)
        {
            if (!this.autoHideHeaders || !this.Visible || this.MenuOpen || this.draggingTab != null)
                return;
            var form = this.FindForm();
            if (form == null || (!form.ContainsFocus && Form.ActiveForm != form)) return;
            Point point = this.PointToClient(Control.MousePosition);
            int revealHeight = this.showTabs ? this.headers.Height : Math.Max(3, this.Font.Height / 3);
            bool inside = point.X >= 0 && point.X < this.ClientSize.Width
                && point.Y >= 0 && point.Y < revealHeight;
            if (inside != this.showTabs) this.ShowTabs = inside;
        }

        private void ReleaseTabOwnership()
        {
            foreach (var tab in this.tabs.ToArray())
            {
                tab.TextChanged -= this.TabHeaderChanged;
                tab.HeaderChanged -= this.TabHeaderChanged;
                tab.Disposed -= this.TabDisposed;
                tab.OwnerHost = null;
            }
            this.tabs.Clear();
            this.buttons.Clear();
            this.selectedItem = null;
            this.pressedTab = null;
            this.draggingTab = null;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (this.headers != null) this.headers.Font = this.Font;
        }
    }
}
