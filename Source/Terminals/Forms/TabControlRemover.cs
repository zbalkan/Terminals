using System;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Forms;

namespace Terminals
{
    /// <summary>
    /// Extract closing tab related method from MainForm
    /// </summary>
    internal class TabControlRemover
    {
        private readonly Settings settings;

        private readonly MainForm mainForm;

        private readonly TerminalTabsSelectionControler selectionControler;

        private readonly TerminalTabsHost tcTerminals;

        internal TabControlRemover(Settings settings, MainForm mainForm,
            TerminalTabsSelectionControler selectionControler, TerminalTabsHost tcTerminals)
        {
            this.settings = settings;
            this.mainForm = mainForm;
            this.selectionControler = selectionControler;
            this.tcTerminals = tcTerminals;
            this.tcTerminals.TabClosing += this.TcTerminals_TabControlItemClosing;
            this.tcTerminals.TabClosed += this.TcTerminals_TabControlItemClosed;
        }

        internal void Disconnect()
        {
            try
            {
                TerminalTabControlItem tabToClose = this.tcTerminals.SelectedItem;
                this.tcTerminals.CloseTab(tabToClose);
            }
            catch (Exception exc)
            {
                Logging.Error("Disconnecting a tab threw an exception", exc);
            }
        }

        private void TcTerminals_TabControlItemClosed(object sender, TerminalTabEventArgs e)
        {
            this.RestoreWindowAfterLastClosed();
        }

        private void TcTerminals_TabControlItemClosing(object sender, TerminalTabClosingEventArgs e)
        {
            // we have to check the connection state in case tab is closing because of lost connection
            IConnection currentConnection = e.Item.Connection;
            if (currentConnection != null && currentConnection.Connected)
            {
                if (!this.AskToClose(e.Item))
                    e.Cancel = true;
            }
        }

        internal void OnDisconnected(Connection connection)
        {
            // Process.Exited is called from a worker thread. Marshall the
            // entire tab lookup and removal onto the WinForms UI thread.
            // BeginInvoke never blocks a process-exit callback behind a dialog,
            // disposal or another UI operation.
            if (this.mainForm.IsDisposed || !this.mainForm.IsHandleCreated)
                return;

            if (this.mainForm.InvokeRequired)
            {
                try
                {
                    this.mainForm.BeginInvoke(new Action<Connection>(this.RemoveDisconnectedTab),
                        connection);
                }
                catch (InvalidOperationException) { } // Main form is closing

            }
            else
                this.RemoveDisconnectedTab(connection);
        }

        private void RemoveDisconnectedTab(Connection connection)
        {
            if (this.mainForm.IsDisposed || connection == null)
                return;

            connection.OnDisconnected -= this.mainForm.OnDisconnected;
            // The user may have closed the tab before the queued callback ran.
            TerminalTabControlItem tabPage = new TabControlFilter(this.tcTerminals)
                .FindTabToClose(connection);
            if (tabPage != null)
                this.CloseTabPage(tabPage);
            else
                this.selectionControler.CloseDisconnectedWindow(connection);
        }

        private void CloseTabPage(TerminalTabControlItem tabPage)
        {
            bool wasSelected = tabPage.Selected;
            this.tcTerminals.ForceCloseTab(tabPage);

            if (wasSelected)
                this.mainForm.OnLeavingFullScreen();

            this.mainForm.UpdateControls();
        }

        private bool AskToClose(TerminalTabControlItem tab)
        {
            if (this.settings.WarnOnConnectionClose)
            {
                string message = Program.Resources.GetString("Areyousurethatyouwanttodisconnectfromtheactiveterminal");
                string title = Program.Resources.GetString("Terminals");
                YesNoDisableResult answer = YesNoDisableForm.ShowDialog(title, message + Environment.NewLine + tab.Title);
                if (answer.Disable)
                    this.settings.WarnOnConnectionClose = false;

                return answer.Result == DialogResult.Yes;
            }

            return true;
        }



        private void RestoreWindowAfterLastClosed()
        {
            if (this.settings.RestoreWindowOnLastTerminalDisconnect)
            {
                if (this.tcTerminals.Items.Count == 0)
                    this.mainForm.FullScreen = false;
            }
        }
    }
}