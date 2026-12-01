using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Terminals.Properties;

namespace Terminals.Updates
{
    internal class UpdateManager
    {
        private readonly Func<string> readReleases;

        public UpdateManager() : this(DownloadReleases)
        {
        }

        internal UpdateManager(Func<string> readReleases)
        {
            this.readReleases = readReleases;
        }

        private static string DownloadReleases()
        {
            using (var client = new WebClient())
            {
                string agent = "Terminals/" + Program.Info.Version;
                client.Headers.Add("Accept", "application/json");
                client.Headers.Add("User-Agent", agent);
                var settings = Configuration.Settings.Instance;
                client.Proxy = CreateProxy(settings.UseProxy, settings.ProxyAddress, settings.ProxyPort);
                return client.DownloadString(Settings.Default.ReleasesUrl);
            }
        }

        // Keep the system proxy in automatic mode; a manual address is a host,
        // not an arbitrary URL or a URI containing credentials.
        internal static IWebProxy CreateProxy(bool useProxy, string address, int port)
        {
            if (!useProxy)
                return WebRequest.DefaultWebProxy;

            string host = (address ?? string.Empty).Trim();
            if (Uri.CheckHostName(host) == UriHostNameType.Unknown || port < 1 || port > 65535)
                throw new ArgumentException("Enter a proxy hostname or IP address and a port from 1 to 65535.");

            return new WebProxy(new UriBuilder(Uri.UriSchemeHttp, host, port).Uri);
        }

        /// <summary>
        /// Check for available application updates.
        /// </summary>
        internal Task<ReleaseInfo> CheckForUpdates()
        {
            return Task.Run(() => this.CheckForPublishedRelease(Program.Info.Version));
        }

        internal ReleaseInfo CheckForPublishedRelease(Version currentVersion)
        {
            try
            {
                return this.TryCheckForPublishedRelease(currentVersion);
            }
            catch (Exception exception)
            {
                Logging.Error("Failed during Check for release.", exception);
                return ReleaseInfo.NotAvailable;
            }
        }

        /// <summary>
        /// Check the configured JSON release feed for a newer version.
        /// Returns not null info about obtained current release.
        /// ReleaseInfo.NotAvailable in a case, new version was not checked or current version is the latest.
        /// </summary>
        private ReleaseInfo TryCheckForPublishedRelease(Version currentVersion)
        {
            var checksFile = new UpdateChecksFile();
            if (!checksFile.ShouldCheckForUpdate)
                return ReleaseInfo.NotAvailable;

            ReleaseInfo release = this.ReadLatestReleaseInfo(currentVersion);
            checksFile.WriteLastCheck();
            return release;
        }

        private ReleaseInfo ReadLatestReleaseInfo(Version currentVersion)
        {
            string downloaded = this.readReleases();
            Release[] feed = JsonConvert.DeserializeObject<Release[]>(downloaded);

            if (feed == null)
                throw new JsonSerializationException("Expected a release array.");
            {
                Release newestRelease = SelectNewestRelease(feed, currentVersion);
                if (newestRelease != null)
                    return new ReleaseInfo(newestRelease.Published, newestRelease.Version.Revision == 0 ? newestRelease.Version.ToString(3) : newestRelease.Version.ToString());
            }

            return ReleaseInfo.NotAvailable;
        }

        private static Release SelectNewestRelease(Release[] feed, Version currentVersion)
        {
            return feed.Where(item => item != null && !item.Draft && !item.Prerelease &&
                                      item.Version != null && item.Version > Release.NormalizeVersion(currentVersion))
                       .OrderByDescending(selected => selected.Version)
                       .FirstOrDefault();
        }
    }
}