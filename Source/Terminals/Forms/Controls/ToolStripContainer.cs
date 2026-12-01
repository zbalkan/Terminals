using System;
using System.Drawing;
using System.Windows.Forms;
using Terminals.Configuration;

namespace Terminals.Forms.Controls
{
    /// <summary>
    /// Extens Windows Forms ToolStripContainer to provide load and save its layout
    /// </summary>
    internal partial class ToolStripContainer : System.Windows.Forms.ToolStripContainer
    {
        public ToolStripContainer()
        {
            InitializeComponent();
        }

        #region Menu and toolbars

        internal ToolStrip ToolbarStd { get; set; }
        internal ToolStripMenuItem StandardToolbarToolStripMenuItem { get; set; }
        internal ToolStrip FavoriteToolBar { get; set; }
        internal ToolStripMenuItem ToolStripMenuItemShowHideFavoriteToolbar { get; set; }
        internal ToolStrip SpecialCommandsToolStrip { get; set; }
        internal ToolStripMenuItem ShortcutsToolStripMenuItem { get; set; }
        internal MenuStrip MenuStrip { get; set; }
        internal ToolStripMenuItem MenubarMenuItem { get; set; }

        private bool menuSuppressed;

        internal void SetMenuVisibility(bool visible)
        {
            this.MenubarMenuItem.Checked = visible;
            this.MenuStrip.Visible = visible && !this.menuSuppressed;
        }

        internal void SetMenuSuppressed(bool suppressed)
        {
            this.menuSuppressed = suppressed;
            SetMenuVisibility(this.MenubarMenuItem.Checked);
        }
        internal ToolStrip TsRemoteToolbar { get; set; }

        #endregion

        private bool favoriteToolbarSuppressed;

        internal void SetFavoriteToolbarSuppressed(bool suppressed)
        {
            this.favoriteToolbarSuppressed = suppressed;
            UpdateFavoriteToolbarVisibility();
        }

        internal void UpdateFavoriteToolbarVisibility()
        {
            this.FavoriteToolBar.Visible = this.ToolStripMenuItemShowHideFavoriteToolbar.Checked
                && this.FavoriteToolBar.Items.Count > 0 && !this.favoriteToolbarSuppressed;
        }

        internal void AssignToolStripsLocationChangedEventHandler()
        {
            this.ToolbarStd.EndDrag += new EventHandler(this.OnToolStripLocationChanged);
            this.FavoriteToolBar.EndDrag += new EventHandler(this.OnToolStripLocationChanged);
            this.TsRemoteToolbar.EndDrag += new EventHandler(this.OnToolStripLocationChanged);
        }

        private void OnToolStripLocationChanged(object sender, EventArgs e)
        {
            SaveLayout();
        }

        internal void SaveLayout()
        {
            try
            {
                this.SaveAllPanels();
            }
            catch (Exception exception) // User doesnt have to be able save the file
            {
                Logging.Info("Unable to save toolstrip settings", exception);
                MessageBox.Show("Terminals", "Terminals was unable to save your toolstrip settings.",
                                MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            }
        }

        private void SaveAllPanels()
        {
            CaptureLayout().Save();
        }

        internal ToolStripSettings CaptureLayout()
        {
            var newSettings = new ToolStripSettings();
            SaveToolStripPanel(this.TopToolStripPanel, "Top", newSettings);
            SaveToolStripPanel(this.LeftToolStripPanel, "Left", newSettings);
            SaveToolStripPanel(this.RightToolStripPanel, "Right", newSettings);
            SaveToolStripPanel(this.BottomToolStripPanel, "Bottom", newSettings);
            // Hidden strips may be absent from the panel's rows. Keep the
            // requested visibility separate from effective visibility.
            EnsureFavoriteToolbarSetting(newSettings);
            newSettings.Add(newSettings.Count, new ToolStripSetting
            {
                Name = this.MenuStrip.Name,
                Dock = "Top",
                Visible = this.MenubarMenuItem.Checked
            });
            return newSettings;
        }

        private void EnsureFavoriteToolbarSetting(ToolStripSettings settings)
        {
            foreach (ToolStripSetting setting in settings.Values)
            {
                if (setting.Name == this.FavoriteToolBar.Name)
                    return;
            }

            var parent = this.FavoriteToolBar.Parent;
            var dock = parent == this.LeftToolStripPanel ? "Left"
                : parent == this.RightToolStripPanel ? "Right"
                : parent == this.BottomToolStripPanel ? "Bottom" : "Top";
            int key = settings.Count;
            while (settings.ContainsKey(key))
                key++;
            settings.Add(key, new ToolStripSetting
            {
                Name = this.FavoriteToolBar.Name,
                Dock = dock,
                Left = this.FavoriteToolBar.Left,
                Top = this.FavoriteToolBar.Top,
                Visible = this.ToolStripMenuItemShowHideFavoriteToolbar.Checked
            });
        }

        private void SaveToolStripPanel(ToolStripPanel panel, String position, ToolStripSettings newSettings)
        {
            for (Int32 rowIndex = 0; rowIndex < panel.Rows.Length; rowIndex++)
            {
                ToolStripPanelRow row = panel.Rows[rowIndex];
                SaveToolStripRow(row, newSettings, position, rowIndex);
            }
        }

        private void SaveToolStripRow(ToolStripPanelRow row, ToolStripSettings newSettings, String position, int rowIndex)
        {
            foreach (ToolStrip strip in row.Controls)
            {
                ToolStripSetting setting = new ToolStripSetting();
                setting.Dock = position;
                setting.Row = rowIndex;
                setting.Left = strip.Left;
                setting.Top = strip.Top;
                setting.Name = strip.Name;
                setting.Visible = strip == this.FavoriteToolBar
                    ? this.ToolStripMenuItemShowHideFavoriteToolbar.Checked : strip.Visible;
                newSettings.Add(newSettings.Count, setting);
            }
        }

        internal void LoadToolStripsState()
        {
            RestoreLayout(ToolStripSettings.Load());
        }

        internal void RestoreLayout(ToolStripSettings newSettings)
        {
            if (newSettings != null && newSettings.Count > 0)
            {
                EnsureFavoriteToolbarSetting(newSettings);
                this.SuspendLayout();
                try
                {
                    this.ClearAllPanels();
                    ReJoinAllPanels(newSettings);

                    // Joining can reset positions or reorder toolbars.
                    AplyAllPanelPositions(newSettings);
                }
                finally
                {
                    this.ResumeLayout(true);
                }

                ChangeLockState();
            }
            UpdateFavoriteToolbarVisibility();
        }

        private void ClearAllPanels()
        {
            this.RightToolStripPanel.Controls.Clear();
            this.LeftToolStripPanel.Controls.Clear();
            this.TopToolStripPanel.Controls.Clear();
            this.BottomToolStripPanel.Controls.Clear();
        }

        private void AplyAllPanelPositions(ToolStripSettings newSettings)
        {
            foreach (ToolStripSetting setting in newSettings.Values)
            {
                ToolStrip strip = this.FindToolStripForSetting(setting);
                if (strip == null || strip == this.MenuStrip)
                    continue;
                strip.GripStyle = ToolStripGripStyle.Visible;
                //ChangeToolStripLock(strip);
                ApplyLastPosition(setting, strip);
            }
        }

        private void ReJoinAllPanels(ToolStripSettings newSettings)
        {
            foreach (ToolStripSetting setting in newSettings.Values)
            {
                ToolStrip strip = this.FindToolStripForSetting(setting);
                if (strip == this.MenuStrip)
                {
                    SetMenuVisibility(setting.Visible);
                    continue;
                }
                ToolStripMenuItem menuItem = this.FindMenuForSetting(setting);

                if (menuItem != null)
                {
                    menuItem.Checked = setting.Visible;
                }

                this.RestoreStripLayout(setting, strip);
            }
        }

        private void RestoreStripLayout(ToolStripSetting setting, ToolStrip strip)
        {
            if (strip != null)
            {
                strip.Visible = setting.Visible;
                this.JoinPanelOnLastPosition(strip, setting);
                if (strip == this.FavoriteToolBar)
                    UpdateFavoriteToolbarVisibility();
            }
        }

        private ToolStripMenuItem FindMenuForSetting(ToolStripSetting setting)
        {
            if (setting.Name == this.ToolbarStd.Name)
                return this.StandardToolbarToolStripMenuItem;

            if (setting.Name == this.FavoriteToolBar.Name)
                return this.ToolStripMenuItemShowHideFavoriteToolbar;

            if (setting.Name == this.SpecialCommandsToolStrip.Name)
                return this.ShortcutsToolStripMenuItem;

            return null;
        }

        private ToolStrip FindToolStripForSetting(ToolStripSetting setting)
        {
            if (setting.Name == this.ToolbarStd.Name)
                return this.ToolbarStd;

            if (setting.Name == this.FavoriteToolBar.Name)
                return this.FavoriteToolBar;

            if (setting.Name == this.SpecialCommandsToolStrip.Name)
                return this.SpecialCommandsToolStrip;

            if (setting.Name == this.MenuStrip.Name)
                return this.MenuStrip;

            if (setting.Name == this.TsRemoteToolbar.Name)
                return this.TsRemoteToolbar;

            return null;
        }

        private void JoinPanelOnLastPosition(ToolStrip strip, ToolStripSetting setting)
        {
            ToolStripPanel toolStripPanel = GetToolStripPanelToJoin(setting);
            if (!toolStripPanel.Controls.Contains(strip))
            {
                Point lastPosition = new Point(setting.Left, setting.Top);
                toolStripPanel.Join(strip, lastPosition);
            }
            else // set position only when comming from fullscreen
            {
                ApplyLastPosition(setting, strip);
            }
        }

        private static void ApplyLastPosition(ToolStripSetting setting, ToolStrip strip)
        {
            strip.Left = setting.Left;
            strip.Top = setting.Top;
        }

        private ToolStripPanel GetToolStripPanelToJoin(ToolStripSetting setting)
        {
            switch (setting.Dock)
            {
                case "Left":
                    return this.LeftToolStripPanel;
                case "Right":
                    return this.RightToolStripPanel;
                case "Bottom":
                    return this.BottomToolStripPanel;
                default:  // defensive position
                    return this.TopToolStripPanel;
            }
        }

        private void ChangeToolStripLock(ToolStrip strip)
        {
            if (Settings.Instance.ToolbarsLocked)
                strip.GripStyle = ToolStripGripStyle.Hidden;
            else
                strip.GripStyle = ToolStripGripStyle.Visible;
        }

        /// <summary>
        /// Locks or unlocks the toolstrip panesl
        /// </summary>
        internal void ChangeLockState()
        {
            ChangeToolStripPanelLockState(this.TopToolStripPanel);
            ChangeToolStripPanelLockState(this.RightToolStripPanel);
            ChangeToolStripPanelLockState(this.LeftToolStripPanel);
            ChangeToolStripPanelLockState(this.BottomToolStripPanel);
        }

        private void ChangeToolStripPanelLockState(ToolStripPanel toolStripPanel)
        {
            foreach (ToolStripPanelRow row in toolStripPanel.Rows)
            {
                foreach (ToolStrip toolStrip in row.Controls)
                {
                    if (toolStrip != null)
                    {
                        ChangeToolStripLock(toolStrip);
                    }
                }
            }
        }
    }
}
