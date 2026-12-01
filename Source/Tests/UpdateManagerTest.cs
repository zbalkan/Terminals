using System;
using System.Globalization;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Updates;
using Tests.FilePersisted;

namespace Tests
{
    /// <summary>
    /// Check JSON release notifications without downloading an update package.
    /// Expected implementation of UpdateManager:
    /// - the update check file is written after all checks
    /// - a release is reported only if its version is newer than the current version
    /// - new release should be reported once per day only
    /// </summary>
    [TestClass]
    public class UpdateManagerTest
    {
        private Version currentVersion = new Version(2, 0, 0);

        private readonly DateTime yesterDay = DateTime.UtcNow.Date.AddDays(-1);

        [TestInitialize]
        public void ConfigureTestLab()
        {
            FilePersistedTestLab.SetDefaultFileLocations();

            if (File.Exists(FileLocations.LastUpdateCheck))
                File.Delete(FileLocations.LastUpdateCheck);
        }

        /// <summary>
        /// A current version does not produce a newer-release notification.
        /// </summary>
        [TestMethod]
        public void CurrentBuild_CheckForPublishedRelease_ReturnsNotAvailable()
        {
            this.currentVersion = new Version(4, 0, 0);
            ReleaseInfo checkResult = this.RunUpdateCheck();

            Assert.AreEqual(ReleaseInfo.NotAvailable, checkResult, "New release noticed");
            this.AssertLastUpdateCheck();
        }

        [TestMethod]
        public void OldestBuildDate_CheckForPublishedRelease_ReturnsValidRelease()
        {
            this.currentVersion = new Version(1, 0, 0);
            ReleaseInfo checkResult = this.RunUpdateCheck();

            Assert.AreNotEqual(ReleaseInfo.NotAvailable, checkResult, "Didn't notice new release");
            this.AssertLastUpdateCheck();
        }

        [TestMethod]
        public void TodayCheckedDate_CheckForPublishedRelease_DoesnotUpdateCheckDate()
        {
            var previousCheck = DateTime.UtcNow.Date;
            File.WriteAllText(FileLocations.LastUpdateCheck, previousCheck.ToString(CultureInfo.InvariantCulture));
            ReleaseInfo checkResult = this.RunUpdateCheck();

            Assert.AreEqual(ReleaseInfo.NotAvailable, checkResult, "New release noticed");
            DateTime lastNoticed = this.ParseLastUpdateDate();
            Assert.AreEqual(lastNoticed.Date, previousCheck.Date, "Last update check date wasn't saved");
        }

        [TestMethod]
        public void FailedReleaseDownload_DoesNotRecordSuccessfulCheck()
        {
            var updateManager = new UpdateManager(() => { throw new System.Net.WebException("Unavailable"); });
            Assert.AreEqual(ReleaseInfo.NotAvailable, updateManager.CheckForPublishedRelease(this.currentVersion));
            Assert.IsFalse(File.Exists(FileLocations.LastUpdateCheck));
        }

        [TestMethod]
        public void ReleaseFeed_IgnoresDraftPrereleaseAndNonVersionTags()
        {
            const string feed = "[{\"tag_name\":\"nightly\"},{\"tag_name\":\"v5.0.0\"},{\"tag_name\":\"6.0.0\",\"prerelease\":true},{\"tag_name\":\"7.0.0\",\"draft\":true}]";
            var manager = new UpdateManager(() => feed);
            Assert.AreEqual("5.0.0", manager.CheckForPublishedRelease(new Version(4, 0, 0)).Version);
        }

        [TestMethod]
        public void ManualProxy_ValidatesHostAndPort()
        {
            var proxy = (System.Net.WebProxy)UpdateManager.CreateProxy(true, "proxy.example.invalid", 8080);
            Assert.AreEqual(new Uri("http://proxy.example.invalid:8080/"), proxy.Address);
            Assert.ThrowsExactly<ArgumentException>(() => UpdateManager.CreateProxy(true, "proxy.example.invalid", 0));
            Assert.ThrowsExactly<ArgumentException>(() => UpdateManager.CreateProxy(true, "https://proxy.example.invalid/path", 8080));
            Assert.AreSame(System.Net.WebRequest.DefaultWebProxy, UpdateManager.CreateProxy(false, "invalid address", -1));
        }

        [TestMethod]
        public void EquivalentReleaseVersions_DoNotNotify()
        {
            var manager = new UpdateManager(() => "[{\"tag_name\":\"v5.0.0.0\"}]");
            Assert.AreEqual(ReleaseInfo.NotAvailable, manager.CheckForPublishedRelease(new Version(5, 0, 0)));
        }

        [TestMethod]
        public void FutureCheckDate_DoesNotSuppressCheck()
        {
            File.WriteAllText(FileLocations.LastUpdateCheck, DateTime.UtcNow.AddDays(10).ToString(CultureInfo.InvariantCulture));
            Assert.AreNotEqual(ReleaseInfo.NotAvailable, this.RunUpdateCheck());
            this.AssertLastUpdateCheck();
        }

        [TestMethod]
        public void NullFeed_DoesNotRecordSuccessfulCheck()
        {
            var manager = new UpdateManager(() => "null");
            Assert.AreEqual(ReleaseInfo.NotAvailable, manager.CheckForPublishedRelease(this.currentVersion));
            Assert.IsFalse(File.Exists(FileLocations.LastUpdateCheck));
        }

        [TestMethod]
        public void EmptyFeed_RecordsSuccessfulCheck()
        {
            var manager = new UpdateManager(() => "[]");
            Assert.AreEqual(ReleaseInfo.NotAvailable, manager.CheckForPublishedRelease(this.currentVersion));
            this.AssertLastUpdateCheck();
            Assert.AreEqual(DateTimeKind.Utc, this.ParseLastUpdateDate().Kind);
        }

        [TestMethod]
        public void InvalidFeed_DoesNotRecordSuccessfulCheck()
        {
            var manager = new UpdateManager(() => "{}");
            Assert.AreEqual(ReleaseInfo.NotAvailable, manager.CheckForPublishedRelease(this.currentVersion));
            Assert.IsFalse(File.Exists(FileLocations.LastUpdateCheck));
        }

        private ReleaseInfo RunUpdateCheck()
        {
            const string ReleaseJson = @"
[
{
    ""name"": ""Title"",
    ""tag_name"": ""3.0.0"",
    ""published_at"": ""2017-06-14T20:25:15Z""
}
]";

            var updateManager = new UpdateManager(() => ReleaseJson);
            return updateManager.CheckForPublishedRelease(this.currentVersion);
        }

        private void AssertLastUpdateCheck()
        {
            DateTime lastNoticed = this.ParseLastUpdateDate();
            Assert.IsTrue(lastNoticed.Date > this.yesterDay, "Last update check date wasn't saved");
        }

        private DateTime ParseLastUpdateDate()
        {
            var updateChecksFile = new UpdateChecksFile();
            return updateChecksFile.ReadLastUpdate();
        }
    }
}
