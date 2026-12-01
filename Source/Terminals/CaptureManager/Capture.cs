using System;
using System.IO;
using Terminals.Configuration;
using Terminals.Services;

namespace Terminals.CaptureManager
{
    internal class Capture : IDisposable
    {
        private System.Drawing.Image image;
        private string comments;
        private bool commentsAssigned;
        private string filepath;

        public Capture()
        {
        }

        public bool Delete()
        {
            try
            {
                if (File.Exists(this.FilePath)) File.Delete(this.FilePath);
                if (File.Exists(this.CommentsFilename)) File.Delete(this.CommentsFilename);
                return true;
            }
            catch (Exception ec)
            {
                Logging.Error("Error trying to Delete", ec);
                return false;
            }
        }

        public bool Move(string destination)
        {
            string source = this.FilePath;
            string sourceComments = this.CommentsFilename;
            try
            {
                if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination),
                    StringComparison.OrdinalIgnoreCase))
                    return true;

                string destinationComments = destination + ".comments";
                if (File.Exists(destination) || File.Exists(destinationComments))
                    throw new IOException("A capture or comments file already exists at the destination.");

                File.Move(source, destination);
                try
                {
                    if (File.Exists(sourceComments))
                        File.Move(sourceComments, destinationComments);
                }
                catch
                {
                    // Preserve both files if moving the sidecar fails. Never
                    // delete an existing capture to resolve a collision.
                    File.Move(destination, source);
                    throw;
                }
                this.FilePath = destination;
                return true;
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to move capture", exception);
                return false;
            }
        }

        public void Save()
        {
            if (!this.commentsAssigned)
                return;
            string destination = this.CommentsFilename;
            if (string.IsNullOrWhiteSpace(this.comments))
            {
                File.Delete(destination);
                return;
            }
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool ownsTemporary = false;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsTemporary = true;
                    using (var writer = new StreamWriter(stream))
                        writer.Write(this.comments);
                }
                if (File.Exists(destination))
                    File.Replace(temporary, destination, null);
                else
                    File.Move(temporary, destination);
            }
            finally
            {
                if (ownsTemporary)
                {
                    try { File.Delete(temporary); }
                    catch (Exception exception) { Logging.Error("Unable to remove temporary comments", exception); }
                }
            }
        }

        public void Show()
        {
            ExternalLinks.OpenPath(this.FilePath);
        }

        public Capture(string FilePath)
        {
            this.FilePath = FilePath;
        }

        private string CommentsFilename
        {
            get
            {
                return Path.Combine(Path.GetDirectoryName(this.FilePath), string.Format("{0}.comments", Path.GetFileName(this.filepath)));
            }
        }

        public string Name
        {
            get 
            {
                return Path.GetFileName(this.FilePath);
            }
        }

        public System.Drawing.Image Image
        {
            get
            {
                if (this.image == null)
                {
                    using (var stream = File.OpenRead(this.filepath))
                    using (var decoded = System.Drawing.Image.FromStream(stream))
                    {
                        // Materialise independent pixels; Image.Clone can retain
                        // GDI+ ownership of the original file-backed image.
                        this.image = new System.Drawing.Bitmap(decoded);
                    }
                }

                return this.image; 
            }
        }

        internal System.Drawing.Image CreateThumbnail(System.Drawing.Size size)
        {
            using (var stream = File.OpenRead(this.filepath))
            using (var decoded = System.Drawing.Image.FromStream(stream))
            {
                return new System.Drawing.Bitmap(decoded, size);
            }
        }

        public string Comments
        {
            get 
            {
                if (!this.commentsAssigned && this.comments == null)
                {
                    if (File.Exists(this.CommentsFilename))
                    {
                        this.comments = File.ReadAllText(this.CommentsFilename);
                    }
                }

                return this.comments;
            }

            set 
            {
                this.comments = value;
                this.commentsAssigned = true;
            }
        }

        public void Dispose()
        {
            if (this.image != null)
            {
                this.image.Dispose();
                this.image = null;
            }
        }

        public string FilePath
        {
            get
            {
                return this.filepath;
            }

            set
            {
                this.filepath = value;
            }
        }
    }
}
