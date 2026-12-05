using System;
using System.Windows.Forms;
using Terminals.Data;

namespace Terminals.Forms.EditFavorite
{
    internal partial class RdpSecurityControl : UserControl, IProtocolOptionsControl
    {
        public RdpSecurityControl()
        {
            InitializeComponent();
            this.ServerAuthenticationComboBox.Items.AddRange(new object[]
            {
                "Connect without requiring authentication",
                "Require successful authentication",
                "Warn and allow override"
            });
            this.ServerAuthenticationComboBox.SelectedIndex = 2;
        }

        private void SecuritySettingsEnabledCheckbox_CheckedChanged(object sender, EventArgs e)
        {
            this.panel2.Enabled = this.SecuritySettingsEnabledCheckbox.Checked;
        }

        public void SaveTo(IFavorite favorite)
        {
            var rdpOptions = favorite.ProtocolProperties as RdpOptions;
            if (rdpOptions == null)
                return;

            rdpOptions.ConnectToConsole = this.chkConnectToConsole.Checked;

            int selected = this.ServerAuthenticationComboBox.SelectedIndex;
            rdpOptions.Security.ServerAuthenticationLevel = selected == 3 ? -1 : selected;
            rdpOptions.Security.EnableTLSAuthentication = selected == 2;
            rdpOptions.Security.EnableNLAAuthentication = this.EnableNLAAuthenticationCheckbox.Checked;
            rdpOptions.Security.EnableEncryption = this.EnableEncryptionCheckbox.Checked;

            rdpOptions.Security.Enabled = this.SecuritySettingsEnabledCheckbox.Checked;
            if (this.SecuritySettingsEnabledCheckbox.Checked)
            {
                rdpOptions.Security.WorkingFolder = this.SecurityWorkingFolderTextBox.Text;
                rdpOptions.Security.StartProgram = this.SecuriytStartProgramTextbox.Text;
                rdpOptions.FullScreen = this.SecurityStartFullScreenCheckbox.Checked;
            }
        }

        public void LoadFrom(IFavorite favorite)
        {
            var rdpOptions = favorite.ProtocolProperties as RdpOptions;
            if (rdpOptions == null)
                return;

            this.chkConnectToConsole.Checked = rdpOptions.ConnectToConsole;
            int level = rdpOptions.Security.EffectiveAuthenticationLevel;
            if (level == -1 && this.ServerAuthenticationComboBox.Items.Count == 3)
                this.ServerAuthenticationComboBox.Items.Add("Use native client default (legacy)");
            this.ServerAuthenticationComboBox.SelectedIndex = level == -1 ? 3 : level;
            this.EnableNLAAuthenticationCheckbox.Checked = rdpOptions.Security.EnableNLAAuthentication;
            this.EnableEncryptionCheckbox.Checked = rdpOptions.Security.EnableEncryption;
            this.SecuritySettingsEnabledCheckbox.Checked = rdpOptions.Security.Enabled;
            this.SecurityWorkingFolderTextBox.Text = rdpOptions.Security.WorkingFolder;
            this.SecuriytStartProgramTextbox.Text = rdpOptions.Security.StartProgram;
            this.SecurityStartFullScreenCheckbox.Checked = rdpOptions.FullScreen;
        }
    }
}
