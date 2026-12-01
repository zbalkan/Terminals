using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Forms;

namespace Terminals.CaptureManager
{
    internal partial class CaptureManagerLayout : UserControl
    {
        public const string ControlName = "layout1";
        private TreeNode root = new TreeNode("Capture Root Folder");
        private readonly List<Capture> ownedCaptures = new List<Capture>();

        public CaptureManagerLayout()
        {
            this.InitializeComponent();
            this.Disposed += (sender, args) => this.DisposeCaptures();
        }
        
        private void CaptureManagerLayout_Load(object sender, EventArgs e)
        {
            this.LoadRoot();
            this.viewComboBox.SelectedIndex = 0;
        }

        public void RefreshView()
        {
            if (this.treeViewFolders.SelectedNode != null)
            {
                DirectoryInfo folder = (this.treeViewFolders.SelectedNode.Tag as DirectoryInfo);
                this.LoadFolder(folder.FullName, this.treeViewFolders.SelectedNode);
            }
        }

        private void LoadRoot()
        {
            CaptureManager.EnsureRoot();
            this.root.Tag = new DirectoryInfo(CaptureManager.CaptureRoot);
            AssignImageIndexes(this.root);
            
            this.treeViewFolders.Nodes.Add(this.root);
            this.treeViewFolders.SelectedNode = this.root;
            
            this.LoadFolder(CaptureManager.CaptureRoot, this.root);
            this.root.Expand();
        }

        private static void AssignImageIndexes(TreeNode treeNodeToConfigure)
        {
            treeNodeToConfigure.ImageIndex = 0;
            treeNodeToConfigure.SelectedImageIndex = 1;           
        }

        private void LoadFolder(string Path, TreeNode Parent)
        {
            this.pictureBox1.Image = null;
            this.listViewFiles.Items.Clear();
            this.imageList1.Images.Clear();
            this.DisposeCaptures();
            Parent.Nodes.Clear();
            List<DirectoryInfo> directories;
            Captures c;
            try
            {
                if (Parent != this.root)
                    CaptureManager.RequireContainedPath(CaptureManager.CaptureRoot, Path);
                directories = CaptureManager.LoadCaptureFolder(Path);
                c = CaptureManager.LoadCaptures(Path);
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to enumerate capture folder", exception);
                ShowFileFailure(exception.Message);
                return;
            }
            foreach (DirectoryInfo folder in directories)
            {
                AddNewDirectoryTreeNode(Parent, folder);
            }

            foreach (Capture cap in c)
            {
                try
                {
                    CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                    AddNewCaptureListViewItem(cap);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                    exception is ArgumentException || exception is System.Runtime.InteropServices.ExternalException ||
                    exception is OutOfMemoryException)
                {
                    cap.Dispose();
                    Logging.Error("Unable to load capture: " + cap.FilePath, exception);
                }
            }
        }

        private static void AddNewDirectoryTreeNode(TreeNode Parent, DirectoryInfo folder)
        {
            TreeNode child = new TreeNode(folder.Name);
            AssignImageIndexes(child);
            child.Tag = folder;
            Parent.Nodes.Add(child);
        }

        private void DisposeCaptures()
        {
            foreach (Capture capture in this.ownedCaptures)
                capture.Dispose();
            this.ownedCaptures.Clear();
        }

        private void AddNewCaptureListViewItem(Capture cap)
        {
            ListViewItem item = new ListViewItem();
            item.Tag = cap;
            item.Text = cap.Name;
            item.ToolTipText = cap.FilePath;
            using (Image thumbnail = cap.CreateThumbnail(this.imageList1.ImageSize))
            {
                // Force the native list to own its copy before disposing the source.
                var handle = this.imageList1.Handle;
                item.ImageIndex = this.imageList1.Images.Add(thumbnail, Color.HotPink);
            }
            this.listViewFiles.Items.Add(item);
            this.ownedCaptures.Add(cap);
        }

        private void treeView1_AfterSelect(object sender, TreeViewEventArgs e)
        {
            this.pictureBox1.Image = null;
            this.pictureCommentsTextBox.Text = string.Empty;
            this.saveButton.Enabled = false;
            this.deleteButton.Enabled = false;

            DirectoryInfo dir = (e.Node.Tag as DirectoryInfo);
            this.LoadFolder(dir.FullName, e.Node);
        }

        private void newFolderToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.treeViewFolders.SelectedNode != null)
            {
                DirectoryInfo dir = (this.treeViewFolders.SelectedNode.Tag as DirectoryInfo);
                InputBoxResult result = InputBox.Show("Enter folder Name:", "Create new folder");
                if (result.ReturnCode == DialogResult.OK)
                {
                    string rootFolder = dir.FullName;
                    string fullNewName;
                    try { fullNewName = CaptureManager.ResolveNewFolder(CaptureManager.CaptureRoot, rootFolder, result.Text); }
                    catch (Exception exception) { ShowFileFailure(exception.Message); return; }
                    if (!Directory.Exists(fullNewName))
                    {
                        DirectoryInfo info;
                        try { info = Directory.CreateDirectory(fullNewName); }
                        catch (Exception exception) { ShowFileFailure(exception.Message); return; }
                        TreeNode node = new TreeNode(result.Text);
                        node.Tag = info;
                        this.treeViewFolders.SelectedNode.Nodes.Add(node);
                        this.treeViewFolders.SelectedNode.Expand();
                    }
                }
            }
        }

        private void deleteFolderToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.treeViewFolders.SelectedNode != null && this.treeViewFolders.SelectedNode != this.root)
            {
                DirectoryInfo dir = (this.treeViewFolders.SelectedNode.Tag as DirectoryInfo);
                if (Directory.Exists(dir.FullName))
                {
                    FileInfo[] files;
                    DirectoryInfo[] dirs;
                    try
                    {
                        CaptureManager.RequireContainedPath(CaptureManager.CaptureRoot, dir.FullName);
                        files = dir.GetFiles();
                        dirs = dir.GetDirectories();
                    }
                    catch (Exception exception) { ShowFileFailure(exception.Message); return; }
                    string msg = string.Format("{0}\r\n\r\n", Program.Resources.GetString("ConfirmDeleteSingleFolder"));
                    if (files.Length > 0)
                    {
                        msg += string.Format("The folder \"{0}\" contains {1} files.", this.treeViewFolders.SelectedNode.Text, files.Length);
                    }

                    if (dirs.Length > 0)
                    {
                        msg += string.Format("The folder \"{0}\" contains {1} directories.", this.treeViewFolders.SelectedNode.Text, dirs.Length);
                    }

                    DialogResult result = MessageBox.Show(msg, Program.Resources.GetString("ConfirmCaptionDeleteSingleFolder"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                    if (result == DialogResult.OK)
                    {
                        string rootFolder = dir.FullName;
                        try { Directory.Delete(CaptureManager.RequireContainedPath(CaptureManager.CaptureRoot, rootFolder), true); }
                        catch (Exception exception) { ShowFileFailure(exception.Message); return; }
                        this.treeViewFolders.SelectedNode.Remove();
                    }
                }
                else
                {
                    this.treeViewFolders.SelectedNode.Remove();
                }
            }
        }

        private void listView1_ItemDrag(object sender, ItemDragEventArgs e)
        {
            DoDragDrop(e.Item, DragDropEffects.Move);
        }

        private void treeView1_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.Move;
        }

        private void listView1_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
        }

        private void treeView1_DragDrop(object sender, DragEventArgs e)
        {
            ListViewItem NewNode;

            if (e.Data.GetDataPresent("System.Windows.Forms.ListViewItem", false))
            {
                Point pt = ((TreeView)sender).PointToClient(new Point(e.X, e.Y));
                TreeNode DestinationNode = ((TreeView)sender).GetNodeAt(pt);
                NewNode = (ListViewItem)e.Data.GetData("System.Windows.Forms.ListViewItem");
                Capture c = (NewNode.Tag as Capture);

                if (DestinationNode != null)
                {
                    DirectoryInfo destInfo = (DestinationNode.Tag as DirectoryInfo);
                    string dest = Path.Combine(destInfo.FullName, Path.GetFileName(c.FilePath));
                    try
                    {
                        CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, c.FilePath);
                        CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, dest);
                        if (!c.Move(dest)) ShowFileFailure("Unable to move capture. See the application log.");
                    }
                    catch (Exception exception) { ShowFileFailure(exception.Message); }

                    this.treeView1_AfterSelect(null, new TreeViewEventArgs(this.treeViewFolders.SelectedNode));
                }
            }
        }

        private void listView1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                foreach (ListViewItem lvi in this.listViewFiles.SelectedItems)
                {
                    Capture cap = (lvi.Tag as Capture);
                    try
                    {
                        CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                        cap.Show();
                    }
                    catch (Exception exception) { ShowFileFailure(exception.Message); }
                }
            }
        }

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.pictureBox1.Image = null;
            foreach (Capture capture in this.ownedCaptures)
                capture.Dispose();
            this.pictureCommentsTextBox.Text = string.Empty;
            this.saveButton.Enabled = false;
            this.deleteButton.Enabled = false;
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                Capture cap = (this.listViewFiles.SelectedItems[0].Tag as Capture);
                try
                {
                    CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                    this.pictureBox1.Image = cap.Image;
                    this.pictureCommentsTextBox.Text = cap.Comments;
                    this.saveButton.Enabled = true;
                }
                catch (Exception exception)
                {
                    this.pictureBox1.Image = null;
                    cap.Dispose();
                    Logging.Error("Unable to preview capture: " + cap.FilePath, exception);
                    MessageBox.Show(exception.Message, "Capture preview failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                this.deleteButton.Enabled = true;
            }
        }

        private void listView1_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                this.listViewFiles.ContextMenuStrip.Show();
            }
        }

        /// <summary>
        /// Delete selected listview item on delete key press.
        /// </summary>
        private void listView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                this.deleteFileToolStripMenuItem_Click(null, null);
            }
        }

        private void treeView1_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && this.treeViewFolders.SelectedNode != null)
            {
                this.treeViewFolders.SelectedNode = this.treeViewFolders.HitTest(e.Location).Node;
            }
        }

        private void treeView1_DragOver(object sender, DragEventArgs e)
        {
            Point pos = this.treeViewFolders.PointToClient(new Point(e.X, e.Y));
            TreeViewHitTestInfo hit = this.treeViewFolders.HitTest(pos);

            if (hit.Node != null)
            {
                hit.Node.Expand();
                this.treeViewFolders.SelectedNode = hit.Node;
                e.Effect = DragDropEffects.Move;
            }
        }

        private void treeView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                this.deleteFolderToolStripMenuItem_Click(null, null);
            }
        }

        private void deleteFileToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                int cnt = this.listViewFiles.SelectedItems.Count;
                string msg = string.Empty;
                string cpt = string.Empty;

                if (this.listViewFiles.SelectedItems.Count == 1)
                {
                    msg = Program.Resources.GetString("ConfirmDeleteSingleFile");
                    cpt = Program.Resources.GetString("ConfirmCaptionDeleteSingleItem");
                }
                else
                {
                    msg = string.Format(Program.Resources.GetString("ConfirmDeleteMultipleFiles"), cnt);
                    cpt = Program.Resources.GetString("ConfirmCaptionDeleteMultipleItems");
                }

                if (MessageBox.Show(msg, cpt, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
                {
                    foreach (ListViewItem lvi in this.listViewFiles.SelectedItems)
                    {
                        Capture cap = (lvi.Tag as Capture);
                        try
                        {
                            CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                            if (!cap.Delete()) ShowFileFailure("Unable to delete capture or comments. See the application log.");
                        }
                        catch (Exception exception) { ShowFileFailure(exception.Message); }
                    }
                    this.RefreshView();
                }
            }
        }

        private void copyImageToClipboardToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                Capture cap = (this.listViewFiles.SelectedItems[0].Tag as Capture);
                try
                {
                    CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                    Clipboard.SetImage(cap.Image);
                }
                catch (Exception exception) { ShowFileFailure(exception.Message); }
            }
        }

        private void copyImagePathToClipboardToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                Capture cap = (this.listViewFiles.SelectedItems[0].Tag as Capture);
                try { Clipboard.SetText(cap.FilePath); }
                catch (Exception exception) { ShowFileFailure(exception.Message); }
            }
        }

        private void deleteButton_Click(object sender, EventArgs e)
        {
            this.deleteFileToolStripMenuItem_Click(null, null);
        }

        private void saveButton_Click(object sender, EventArgs e)
        {
            if (this.listViewFiles.SelectedItems != null && this.listViewFiles.SelectedItems.Count > 0)
            {
                Capture cap = (this.listViewFiles.SelectedItems[0].Tag as Capture);
                cap.Comments = this.pictureCommentsTextBox.Text;
                try
                {
                    CaptureManager.RequireContainedCapture(CaptureManager.CaptureRoot, cap.FilePath);
                    cap.Save();
                }
                catch (Exception exception) { ShowFileFailure(exception.Message); }
            }
        }

        private static void ShowFileFailure(string message)
        {
            MessageBox.Show(message, "Capture operation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void View_SelectedIndexChanged(object sender, EventArgs e)
        {
            switch (this.viewComboBox.Text)
            {
                case "Large Icons":
                    this.imageList1.ImageSize = new Size(150, 150);
                    this.listViewFiles.View = View.LargeIcon;
                    break;

                case "Small Icons":
                    this.imageList1.ImageSize = new Size(50, 50);
                    this.listViewFiles.View = View.LargeIcon;
                    break;

                case "List":
                    this.imageList1.ImageSize = new Size(150, 150);
                    this.listViewFiles.View = View.List;
                    break;

                case "Tile":
                    this.imageList1.ImageSize = new Size(150, 150);
                    this.listViewFiles.View = View.Tile;
                    break;

                default:
                    break;
            }

            this.RefreshView();
        }

        private void trackBar1_Scroll(object sender, EventArgs e)
        {
            this.imageList1.ImageSize = new Size(this.trackBarZoom.Value, this.trackBarZoom.Value);
            this.listViewFiles.View = View.LargeIcon;
            this.RefreshView();
        }
    }
}