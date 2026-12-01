using System;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Updates;

namespace Terminals.Forms
{
    internal partial class ProxyOptionPanel : UserControl, IOptionPanel
    {
        private readonly Settings settings = Settings.Instance;

        public ProxyOptionPanel()
        {
            InitializeComponent();
        }

        public void LoadSettings()
        {
            this.AutoProxyRadioButton.Checked = !settings.UseProxy;
            this.ProxyRadionButton.Checked = settings.UseProxy;
            this.ProxyAddressTextbox.Text = settings.ProxyAddress;
            this.ProxyPortTextbox.Text = (settings.ProxyPort.ToString().Equals("0")) ? "80" : settings.ProxyPort.ToString();
            this.ProxyAddressTextbox.Enabled = settings.UseProxy;
            this.ProxyPortTextbox.Enabled = settings.UseProxy;
        }

        public void SaveSettings()
        {
            ValidateProxySettings();
            if (this.ProxyRadionButton.Checked)
            {
                settings.ProxyAddress = this.ProxyAddressTextbox.Text.Trim();
                settings.ProxyPort = int.Parse(this.ProxyPortTextbox.Text);
            }
            settings.UseProxy = this.ProxyRadionButton.Checked;
        }

        internal void ValidateProxySettings()
        {
            if (!this.ProxyRadionButton.Checked)
                return;

            int port;
            if (!int.TryParse(this.ProxyPortTextbox.Text, out port))
                throw new ArgumentException("Enter a proxy port from 1 to 65535.");
            UpdateManager.CreateProxy(true, this.ProxyAddressTextbox.Text, port);
        }

        private void ProxyRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            this.ProxyAddressTextbox.Enabled = this.ProxyRadionButton.Checked;
            this.ProxyPortTextbox.Enabled = this.ProxyRadionButton.Checked;
        }
    }
}
