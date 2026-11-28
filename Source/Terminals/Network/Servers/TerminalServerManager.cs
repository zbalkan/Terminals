using System;
using System.Windows.Forms;
using System.Threading.Tasks;
using Terminals.Common.Connections;
using Terminals.Data;
using Terminals.Forms;
using Terminals.TerminalServices;

namespace Terminals.Network.Servers
{
    internal partial class TerminalServerManager : UserControl
    {
        private Session selectedSession = null;
        private TerminalServer server;
        private String hostName;
        private bool busy;

        public TerminalServerManager()
        {
            InitializeComponent();
            this.contextMenuStrip1.Opening += (sender, args) =>
            {
                this.sendMessageToolStripMenuItem.Enabled = CanUseSession();
                this.logoffSessionToolStripMenuItem.Enabled = CanUseSession();
                this.rebootServerToolStripMenuItem.Enabled = CanUseServer();
                this.shutdownServerToolStripMenuItem.Enabled = CanUseServer();
            };
            this.ServerNameComboBox.TextChanged += (sender, args) =>
            {
                if (!CanUseServer()) ClearSelection();
            };
            this.dataGridView1.CellMouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Right) return;
                if (args.RowIndex < 0 || args.ColumnIndex < 0)
                {
                    this.dataGridView1.ClearSelection();
                    ClearSelection();
                    return;
                }
                this.dataGridView1.CurrentCell = this.dataGridView1.Rows[args.RowIndex].Cells[args.ColumnIndex];
                SelectSession(args.RowIndex);
            };
        }

        public String HostName
        {
            get { return this.hostName; }
            set
            {
                this.hostName = value;
                this.ServerNameComboBox.Text = this.hostName;
            }
        }

        private IPersistence persistence;

        internal void AssignPersistence(IPersistence persistence)
        {
            this.persistence = persistence;
        }

        public void ForceTSAdmin(string host)
        {
            if (busy) return;
            this.ServerNameComboBox.Text = host;
            this.ConnectButton_Click(null, null);
        }

        public void Connect(string server, bool headless)
        {
            try
            {
                if (busy) return;
                splitContainer1.Panel1Collapsed = headless;
                if (server != String.Empty)
                {
                    this.ServerNameComboBox.Text = server;
                    this.ConnectButton_Click(null, null);
                }
            }
            catch (Exception exc)
            {
                Logging.Error("Connection Failure.", exc);
            }
        }

        private async void ConnectButton_Click(object sender, EventArgs e)
        {
            if (busy || IsDisposed) return;
            string target = this.ServerNameComboBox.Text.Trim();
            if (string.IsNullOrEmpty(target)) return;

            server = null;
            ClearSelection();
            dataGridView1.DataSource = null;
            await RunOperation(async () =>
            {
                TerminalServer loaded = await Task.Run(() => TerminalServer.LoadServer(target));
                if (IsDisposed || Disposing) return;
                if (!loaded.IsATerminalServer)
                    throw new InvalidOperationException("Unable to query Terminal Services on " + target + ". " + string.Join("; ", loaded.Errors));

                server = loaded;
                dataGridView1.DataSource = loaded.Sessions;
                if (dataGridView1.Columns.Count > 1)
                    dataGridView1.Columns[1].Visible = false;
                if (dataGridView1.CurrentRow != null)
                    SelectSession(dataGridView1.CurrentRow.Index);
                if (loaded.Errors.Count > 0)
                    MessageBox.Show(this, string.Join(Environment.NewLine, loaded.Errors),
                        "Terminal Services query warnings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            });
        }

        private bool CanUseServer()
        {
            return !busy && server != null && server.IsATerminalServer &&
                string.Equals(server.ServerName, ServerNameComboBox.Text.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private bool CanUseSession()
        {
            return CanUseServer() && selectedSession != null &&
                string.Equals(selectedSession.ServerName, server.ServerName, StringComparison.OrdinalIgnoreCase);
        }

        private void ClearSelection()
        {
            selectedSession = null;
            propertyGrid1.SelectedObject = null;
            dataGridView2.DataSource = null;
        }

        private void SelectSession(int rowIndex)
        {
            ClearSelection();
            if (server == null || rowIndex < 0 || rowIndex >= dataGridView1.Rows.Count) return;
            selectedSession = dataGridView1.Rows[rowIndex].DataBoundItem as Session;
            if (selectedSession == null) return;
            propertyGrid1.SelectedObject = selectedSession.Client;
            dataGridView2.DataSource = selectedSession.Processes;
        }

        private void DataGridView1_RowEnter(object sender, DataGridViewCellEventArgs e)
        {
            SelectSession(e.RowIndex);
        }

        private async Task RunOperation(Func<Task> operation)
        {
            if (busy || IsDisposed) return;
            busy = true;
            var previousCursor = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                ConnectButton.Enabled = false;
                ServerNameComboBox.Enabled = false;
                dataGridView1.Enabled = false;
                await operation();
            }
            catch (Exception exception)
            {
                Logging.Error("Terminal Services operation failed.", exception);
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, exception.Message, "Terminal Services", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                busy = false;
                if (!IsDisposed && !Disposing)
                {
                    Cursor = previousCursor;
                    ConnectButton.Enabled = true;
                    ServerNameComboBox.Enabled = true;
                    dataGridView1.Enabled = true;
                }
            }
        }

        private void TerminalServerManager_Load(object sender, EventArgs e)
        {
            ServerNameComboBox.Items.Clear();
            foreach (IFavorite favorite in this.persistence.Favorites)
            {
                if (favorite.Protocol == KnownConnectionConstants.RDP)
                {
                    this.ServerNameComboBox.Items.Add(favorite.ServerName);
                }
            }
        }

        private async void SendMessageToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (!CanUseSession()) return;
            Session target = selectedSession;
            var result = InputBox.Show("Enter the message to send.", "Send network message");
            if (result.ReturnCode != DialogResult.OK || string.IsNullOrWhiteSpace(result.Text) || !CanUseSession() || selectedSession != target) return;
            string message = result.Text.Trim();
            await RunOperation(() => Task.Run(() =>
            {
                if (!TerminalServicesAPI.SendMessage(target, "Message from your administrator", message, 0, 10, false))
                    throw new InvalidOperationException("Unable to send message; the session may have changed or access may be denied. Refresh and retry.");
            }));
        }

        private async void LogoffSessionToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (!CanUseSession()) return;
            Session target = selectedSession;
            if (MessageBox.Show(this, "Log off session " + target.SessionID + " on " + target.ServerName + "?",
                "Confirmation Required", MessageBoxButtons.OKCancel, MessageBoxIcon.Exclamation) != DialogResult.OK ||
                !CanUseSession() || selectedSession != target) return;
            await RunOperation(() => Task.Run(() =>
            {
                if (!TerminalServicesAPI.LogOffSession(target, false))
                    throw new InvalidOperationException("Unable to log off; the session may have changed or access may be denied. Refresh and retry.");
            }));
            if (!IsDisposed && !Disposing)
            {
                server = null;
                ClearSelection();
                dataGridView1.DataSource = null;
            }
        }

        private async void RebootServerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await ConfirmShutdown(true);
        }

        private async void ShutdownServerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await ConfirmShutdown(false);
        }

        private async Task ConfirmShutdown(bool reboot)
        {
            if (!CanUseServer()) return;
            TerminalServer target = server;
            if (MessageBox.Show(this, (reboot ? "Reboot " : "Shut down ") + target.ServerName + "?",
                "Confirmation Required", MessageBoxButtons.OKCancel, MessageBoxIcon.Exclamation) != DialogResult.OK ||
                !CanUseServer() || server != target) return;
            await RunOperation(() => Task.Run(() => TerminalServicesAPI.ShutdownSystem(target, reboot)));
            if (!IsDisposed && !Disposing)
            {
                server = null;
                ClearSelection();
                dataGridView1.DataSource = null;
            }
        }

        private void ServerNameComboBox_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                this.ConnectButton_Click(null, null);
            }
        }
    }
}