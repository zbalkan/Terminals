using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Forms.Controls;
using Terminals.Network;
using Terminals.Scanner;

namespace Terminals
{
    internal partial class NetworkScanner : Form
    {
        private readonly IPersistence persistence;

        private NetworkScanManager manager;
        private bool validation;

        private readonly ConnectionManager connectionManager;

        internal NetworkScanner(IPersistence persistence, ConnectionManager connectionManager)
        {
            InitializeComponent();

            this.persistence = persistence;
            this.connectionManager = connectionManager;
            this.checkListPorts.DataSource = this.connectionManager.GetAvailableProtocols();
            this.CheckAllPorts();
            FillTextBoxesFromLocalIp();
            InitScanManager();
            this.gridScanResults.AutoGenerateColumns = false;
            this.bsScanResults.DataSource = new SortableList<NetworkScanResult>();
        }

        private void FillTextBoxesFromLocalIp()
        {
            string localIP = NetworkAdapters.TryGetIPv4LocalAddress();
            string[] ipList = localIP.Split('.');
            this.ATextbox.Text = ipList[0];
            this.BTextbox.Text = ipList[1];
            this.CTextbox.Text = ipList[2];
            this.DTextbox.Text = "1";
            this.ETextbox.Text = "255";
        }

        private void InitScanManager()
        {
            this.manager = new NetworkScanManager(this.connectionManager);
            this.manager.OnAddressScanHit += this.manager_OnScanHit;
            this.manager.OnAddressScanFinished += this.UpdateScanStatus;
        }

        private void ScanButton_Click(object sender, EventArgs e)
        {
            scanProgressBar.Value = 0;

            if (ScanButton.Text == "&Scan")
            {
                this.StartScan();
            }
            else
            {
                StopScan();
            }
        }

        private void StopScan()
        {
            this.manager.StopScan();
            this.ScanStatusLabel.Text = "Stopping scan...";
            this.ScanButton.Enabled = false;
        }

        private async void StartScan()
        {
            if (this.manager.ScanIsRunning)
                return;
            this.bsScanResults.Clear();
            ScanStatusLabel.Text = "Initiating Scan...";
            ScanButton.Text = "Stop";
            string status;
            try
            {
                bool completed = await this.manager.StartScan(this.ATextbox.Text, this.BTextbox.Text,
                    this.CTextbox.Text, this.DTextbox.Text, this.ETextbox.Text, this.GetSelectedPorts());
                status = completed
                    ? String.Format("Completed scan, found: {0} items.", this.bsScanResults.Count)
                    : "Scan stopped.";
            }
            catch (Exception exception)
            {
                Logging.Error("Network scan failed.", exception);
                status = "Scan failed: " + exception.Message;
            }

            if (this.IsDisposed || this.Disposing)
                return;
            this.ScanButton.Text = "&Scan";
            this.ScanButton.Enabled = true;
            this.ScanStatusLabel.Text = status;
            this.scanProgressBar.Value = 0;
        }

        private List<int> GetSelectedPorts()
        {
            return checkListPorts.CheckedItems.OfType<string>()
                .Select(this.connectionManager.GetPort)
                .ToList();
        }

        private void UpdateScanStatus()
        {
            this.scanProgressBar.Maximum = this.manager.AllAddressesToScan;
            this.scanProgressBar.Value = this.manager.DoneAddressScans;
            this.ScanStatusLabel.Text = String.Format("Pending items:{0}",
                this.manager.AllAddressesToScan - this.manager.DoneAddressScans);
        }

        private void manager_OnScanHit(NetworkScanResult result)
        {
            this.bsScanResults.Add(result);
            this.gridScanResults.Refresh();
        }

        private void CheckListPorts_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (e.NewValue == CheckState.Unchecked)
                this.checkBoxAll.Checked = false;
        }

        private void CheckBoxAll_CheckedChanged(object sender, EventArgs e)
        {
            if (this.checkBoxAll.Checked)
                this.CheckAllPorts();
        }

        private void CheckAllPorts()
        {
            for (int index = 0; index < this.checkListPorts.Items.Count; index++)
            {
                this.checkListPorts.SetItemChecked(index, true);
            }
        }

        private void AddAllButton_Click(object sender, EventArgs e)
        {
            this.Cursor = Cursors.WaitCursor;
            String tags = GetTagsToApply();
            List<FavoriteConfigurationElement> favoritesToImport = GetFavoritesFromBindingSource(tags);
            ImportSelectedItems(favoritesToImport);
        }

        private List<FavoriteConfigurationElement> GetFavoritesFromBindingSource(String tags)
        {
            List<FavoriteConfigurationElement> favoritesToImport = new List<FavoriteConfigurationElement>();
            foreach (DataGridViewRow scanResultRow in this.gridScanResults.SelectedRows)
            {
                    var computer = scanResultRow.DataBoundItem as NetworkScanResult;
                    var favorite = computer.ToFavorite(tags);
                    favoritesToImport.Add(favorite);
            }
            return favoritesToImport;
        }

        private string GetTagsToApply()
        {
            String tags = this.TagsTextbox.Text;
            tags = tags.Replace("Groups...", String.Empty).Trim();
            return tags;
        }

        private void ImportSelectedItems(List<FavoriteConfigurationElement> favoritesToImport)
        {
            var managedImport = new ImportWithDialogs(this, this.persistence, this.connectionManager);
            managedImport.Import(favoritesToImport);
        }

        private void NetworkScanner_FormClosing(object sender, FormClosingEventArgs e)
        {
            try
            {
                this.manager.StopScan();
            }
            catch (Exception exc)
            {
                Logging.Info("Network Scanner failed to stop scan at close", exc);
            }
        }

        private void CancelButton_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        /// <summary>
        /// Validate text boxes to allow inser only byte.
        /// </summary>
        private void IPTextbox_TextChanged(object sender, EventArgs e)
        {
            if (validation)
                return; // prevent stack overflow

            byte testValue;
            validation = true;
            TextBox textBox = sender as TextBox;
            bool isValid = Byte.TryParse(textBox.Text, NumberStyles.None, null,  out testValue);

            if (!isValid && validation)
                textBox.Text = textBox.Tag.ToString();
            else
                textBox.Tag = textBox.Text;

            validation = false;
        }

        private void GridScanResults_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            DataGridViewColumn lastSortedColumn = this.gridScanResults.FindLastSortedColumn();
            DataGridViewColumn column = this.gridScanResults.Columns[e.ColumnIndex];

            SortOrder newSortDirection = SortableUnboundGrid.GetNewSortDirection(lastSortedColumn, column);
            var data = this.bsScanResults.DataSource as SortableList<NetworkScanResult>;
            this.bsScanResults.DataSource = data.SortByProperty(column.DataPropertyName, newSortDirection);
            column.HeaderCell.SortGlyphDirection = newSortDirection;
        }
    }
}
