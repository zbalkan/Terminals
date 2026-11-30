using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Connections;

namespace Tests.UserInterface
{
    [TestClass]
    public class TerminalTabsHostTests
    {
        [STATestMethod]
        public void SelectionAndReorderingRetainExistingConnectionContent()
        {
            using (var host = new TerminalTabsHost())
            using (var first = new TerminalTabControlItem("First"))
            using (var second = new TerminalTabControlItem("Second"))
            using (var content = new Panel())
            {
                first.Controls.Add(content);
                host.AddTab(first);
                host.AddTab(second);
                host.SelectedItem = second;
                host.MoveTab(first, 1);
                CollectionAssert.AreEqual(new[] { second, first }, host.Items.ToArray());
                Assert.AreSame(second, host.SelectedItem);
                Assert.AreSame(first, content.Parent);
                Assert.IsFalse(content.IsDisposed);
                host.SelectedItem = first;
                Assert.IsTrue(first.Selected);
            }
        }

        [STATestMethod]
        public void TransferAndHeaderVisibilityDoNotDisposeOrReplaceHostedContent()
        {
            using (var main = new TerminalTabsHost())
            using (var detached = new TerminalTabsHost())
            using (var window = new Form())
            using (var tab = new TerminalTabControlItem("Connection"))
            using (var content = new Panel { Tag = "state" })
            {
                window.Controls.Add(detached);
                tab.Controls.Add(content);
                main.AddTab(tab);
                IntPtr mainHandle = main.Handle;
                IntPtr contentHandle = content.Handle;
                main.ShowTabs = false;
                main.ShowTabs = true;
                Assert.AreEqual(contentHandle, content.Handle);
                detached.AddTab(tab);
                Assert.AreSame(detached, tab.OwnerHost);
                Assert.AreEqual(0, main.Items.Count);
                Assert.AreSame(tab, detached.SelectedItem);
                Assert.AreSame(tab, content.Parent);
                Assert.IsFalse(content.IsDisposed);
                main.AddTab(tab);
                Assert.AreSame(main, tab.OwnerHost);
                Assert.AreEqual(0, detached.Items.Count);
                Assert.AreSame(tab, main.SelectedItem);
                Assert.AreEqual("state", content.Tag);
                Assert.IsFalse(content.IsDisposed);
            }
        }

        [STATestMethod]
        public void CancelledClosePreservesExplicitTargetAndCurrentSelection()
        {
            using (var host = new TerminalTabsHost())
            using (var first = new TerminalTabControlItem("First"))
            using (var second = new TerminalTabControlItem("Second"))
            {
                var connection = new Mock<IConnection>();
                first.Connection = connection.Object;
                host.AddTab(first);
                host.AddTab(second);
                host.SelectedItem = second;
                host.TabClosing += (sender, args) =>
                {
                    Assert.AreSame(first, args.Item);
                    args.Cancel = true;
                    Assert.IsFalse(host.CloseTab(first), "Recursive confirmation must be rejected.");
                };
                Assert.IsFalse(host.CloseTab(first));
                Assert.AreSame(second, host.SelectedItem);
                Assert.AreEqual(2, host.Items.Count);
                connection.Verify(value => value.Dispose(), Times.Never());
            }
        }

        [STATestMethod]
        public void SelectionChangeDuringConfirmationDoesNotCloseDifferentTab()
        {
            using (var host = new TerminalTabsHost())
            using (var first = new TerminalTabControlItem("First"))
            using (var second = new TerminalTabControlItem("Second"))
            {
                var firstConnection = new Mock<IConnection>();
                var secondConnection = new Mock<IConnection>();
                first.Connection = firstConnection.Object;
                second.Connection = secondConnection.Object;
                host.AddTab(first);
                host.AddTab(second);
                host.TabClosing += (sender, args) => host.SelectedItem = second;
                Assert.IsTrue(host.CloseTab(first));
                Assert.AreSame(second, host.SelectedItem);
                Assert.AreEqual(1, host.Items.Count);
                Assert.IsTrue(first.IsDisposed);
                firstConnection.Verify(value => value.Dispose(), Times.Once());
                secondConnection.Verify(value => value.Dispose(), Times.Never());
            }
        }

        [STATestMethod]
        public void DisconnectionDuringConfirmationDisposesOnce()
        {
            using (var host = new TerminalTabsHost())
            using (var tab = new TerminalTabControlItem("Connection"))
            {
                var connection = new Mock<IConnection>();
                tab.Connection = connection.Object;
                host.AddTab(tab);
                int closed = 0;
                host.TabClosed += (sender, args) => closed++;
                host.TabClosing += (sender, args) => Assert.IsTrue(host.ForceCloseTab(tab));
                Assert.IsFalse(host.CloseTab(tab));
                Assert.AreEqual(0, host.Items.Count);
                Assert.IsNull(host.SelectedItem);
                Assert.AreEqual(1, closed);
                Assert.IsFalse(host.ForceCloseTab(tab));
                connection.Verify(value => value.Dispose(), Times.Once());
            }
        }

        [STATestMethod]
        public void DisposingHostDisposesAttachedConnectionOnce()
        {
            var connection = new Mock<IConnection>();
            var host = new TerminalTabsHost();
            var tab = new TerminalTabControlItem("Connection") { Connection = connection.Object };
            host.AddTab(tab);
            host.Dispose();
            tab.Dispose();
            connection.Verify(value => value.Dispose(), Times.Once());
            Assert.IsTrue(tab.IsDisposed);
            Assert.IsNull(tab.OwnerHost);
            Assert.AreEqual(0, host.Items.Count);
        }

        [STATestMethod]
        public void MenuSelectionUsesTabIdentityEvenWithDuplicateTitles()
        {
            using (var host = new TerminalTabsHost())
            using (var first = new TerminalTabControlItem("Duplicate"))
            using (var second = new TerminalTabControlItem("Duplicate"))
            {
                host.AddTab(first);
                host.AddTab(second);
                host.RebuildTabsMenu();
                Assert.AreEqual(2, host.Menu.Items.Count);
                var secondMenu = host.Menu.Items.Cast<ToolStripItem>().Single(item => item.Tag == second);
                secondMenu.PerformClick();
                Assert.AreSame(second, host.SelectedItem);
            }
        }

        [STATestMethod]
        public void ClosingControlBackedConnectionDisposesItOnce()
        {
            using (var host = new TerminalTabsHost())
            using (var tab = new TerminalTabControlItem("Control"))
            {
                var connection = new CountingConnection();
                tab.Connection = connection;
                tab.Controls.Add(connection);
                host.AddTab(tab);
                Assert.IsTrue(host.CloseTab(tab));
                Assert.IsTrue(connection.IsDisposed);
                Assert.AreEqual(1, connection.DisposeCalls);
                tab.Dispose();
                Assert.AreEqual(1, connection.DisposeCalls);
            }
        }

        private sealed class CountingConnection : Connection
        {
            internal int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) this.DisposeCalls++;
                base.Dispose(disposing);
            }
        }

        [STATestMethod]
        public void ClosingDetachedHostDisposesConnectionButReattachmentDoesNot()
        {
            using (var main = new TerminalTabsHost())
            using (var detached = new TerminalTabsHost())
            using (var tab = new TerminalTabControlItem("Connection"))
            {
                var connection = new Mock<IConnection>();
                tab.Connection = connection.Object;
                main.AddTab(tab);
                detached.AddTab(tab);
                main.AddTab(tab);
                connection.Verify(value => value.Dispose(), Times.Never());
                detached.AddTab(tab);
                detached.ForceCloseTab(tab);
                connection.Verify(value => value.Dispose(), Times.Once());
            }
        }
    }
}
