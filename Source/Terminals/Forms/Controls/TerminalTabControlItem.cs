using System;
using System.Windows.Forms;
using Terminals.Connections;
using Terminals.Data;

namespace Terminals
{
    internal partial class TerminalTabControlItem : Panel
    {
        /// <summary>
        /// Gets or sets the associated favorite.
        /// Not all tabs are using it, so it is optional.
        /// </summary>
        public IConnection Connection { get; set; }
        internal TerminalTabsHost OwnerHost { get; set; }
        internal bool Selected { get { return this.OwnerHost?.SelectedItem == this; } }
        internal string Title { get { return this.Text; } set { this.Text = value; } }
        private string toolTipText = string.Empty;
        private bool canClose = true;
        internal event EventHandler HeaderChanged;

        internal string ToolTipText
        {
            get { return this.toolTipText; }
            set { this.toolTipText = value; this.HeaderChanged?.Invoke(this, EventArgs.Empty); }
        }

        internal bool CanClose
        {
            get { return this.canClose; }
            set { this.canClose = value; this.HeaderChanged?.Invoke(this, EventArgs.Empty); }
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    IConnection connection = this.Connection;
                    this.Connection = null;
                    var control = connection as Connection;
                    if (control != null)
                    {
                        var main = control.ParentForm as MainForm;
                        if (main != null) control.OnDisconnected -= main.OnDisconnected;
                        if (control.Parent == this) this.Controls.Remove(control);
                        if (!control.IsDisposed && !control.Disposing) control.Dispose();
                    }
                    else
                        connection?.Dispose();
                }
            }
            finally
            {
                base.Dispose(disposing);
            }
        }

        /// <summary>
        /// Gets or sets the associated configured favorite.
        /// Not all tabs are using it, so it is optional.
        /// Differs from the original connection used to open the connection.
        /// </summary>
        public IFavorite Favorite
        {
            get
            {
                if (this.Connection == null)
                    return null;

                return this.Connection.Favorite;
            }
        }

        public IFavorite OriginFavorite
        {
            get
            {
                if (this.Connection == null)
                    return null;

                return this.Connection.OriginFavorite;
            }
        }

        public TerminalTabControlItem(string caption)
        {
            InitializeComponent();
            this.Title = caption;
        }
    }
}
