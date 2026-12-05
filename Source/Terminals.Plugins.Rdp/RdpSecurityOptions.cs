using System;

namespace Terminals.Data
{
    [Serializable]
    public class RdpSecurityOptions
    {
        public Boolean Enabled { get; set; }
        public Boolean EnableEncryption { get; set; }
        
        public Boolean EnableTLSAuthentication { get; set; }

        // -1 preserves the historical TLS flag and native client default.
        public int ServerAuthenticationLevel { get; set; } = -1;

        [System.Xml.Serialization.XmlIgnore]
        public int EffectiveAuthenticationLevel => ServerAuthenticationLevel == -1
            ? (EnableTLSAuthentication ? 2 : -1) : ServerAuthenticationLevel;
        public Boolean EnableNLAAuthentication { get; set; } = true;

        private string workingFolder;
        public String WorkingFolder
        {
            get
            {
                return this.workingFolder;
            }
            set
            {
                this.workingFolder = value;
            }
        }

        private string startProgram;
        public String StartProgram
        {
            get
            {
                return this.startProgram;
            }
            set
            {
                this.startProgram = value;
            }
        }

        internal RdpSecurityOptions Copy()
        {
            return new RdpSecurityOptions
                {
                    Enabled = this.Enabled,
                    EnableEncryption = this.EnableEncryption,
                    EnableNLAAuthentication = this.EnableNLAAuthentication,
                    EnableTLSAuthentication = this.EnableTLSAuthentication,
                    ServerAuthenticationLevel = this.ServerAuthenticationLevel,
                    WorkingFolder = this.WorkingFolder,
                    StartProgram = this.StartProgram
                };
        }
    }
}
