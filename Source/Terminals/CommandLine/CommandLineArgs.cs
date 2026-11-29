using System;
using System.Runtime.Serialization;
using Terminals.Common.Connections;
using Terminals.Configuration;

namespace Terminals.CommandLine
{
    /// <summary>
    /// Container for parsed command line arguments for whole application
    /// </summary>
    [DataContract]
    public class CommandLineArgs
    {
        [DataMember]
        public string url;

        [DataMember]
        public string favs;

        [DataMember]
        public string configFile;

        [DataMember]
        public string credentialsFile;

        [DataMember]
        public string favoritesFile;

        [DataMember]
        public bool AutomaticallyUpdate; // Retained for legacy command lines and forwarded arguments.

        [DataMember]
        public bool console;

        [DataMember]
        public string machine;

        [DataMember]
        public bool fullscreen;

        [DataMember]
        public bool reuse;


        internal string[] Favorites
        {
            get
            {
                if (HasFavorites)
                {
                   if(favs.Contains(","))
                    return favs.Split(',');

                    return new string[] {favs};
                }

                return new string[0];
            }
        }

        private bool HasFavorites
        {
            get { return !String.IsNullOrEmpty(this.favs); }
        }

        internal bool HasUrlDefined
        {
            get { return !String.IsNullOrEmpty(this.url) && !String.IsNullOrEmpty(this.UrlServer); }
        }

        internal string UrlServer
        {
            get
            {
                String server;
                Int32 port;
                ProtocolHandler.Parse(this.url, out server, out port);
                return server;
            }
        }

        internal int UrlPort
        {
            get
            {
                if (HasUrlDefined)
                {
                    String server;
                    Int32 port;
                    ProtocolHandler.Parse(this.url, out server, out port);
                    return port;
                }
                return KnownConnectionConstants.HTTPPort;
            }
        }

        internal bool HasMachineDefined
        {
            get { return !String.IsNullOrEmpty(this.machine); }
        }

        internal string MachineName
        {
            get
            {
                if (HasMachineDefined)
                {
                    Int32 index = this.machine.IndexOf(":");
                    if (index > 0)
                        return this.machine.Substring(0, index);
                }

                return this.machine;
            }
        }

        internal int Port
        {
            get
            {
                if (HasMachineDefined)
                {
                    Int32 index = this.machine.IndexOf(":");
                    if (index > 0)
                    {
                        Int32 port;
                        String portText = this.machine.Substring(index + 1);
                        if (Int32.TryParse(portText, out port))
                            return port;
                    }
                }

                return KnownConnectionConstants.RDPPort;
            }
        }

        internal bool SingleInstance
        {
            get
            {
                return Settings.Instance.SingleInstance || this.reuse;
            }
        }
    }
}
