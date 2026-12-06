using System.Collections.Generic;
using System.Data.Entity;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Connections;
using Terminals.Connections.VNC;
using Terminals.Data;
using Terminals.Data.Credentials;
using Terminals.Data.DB;
using Tests.Connections;
using Tests.Helpers;

namespace Tests.SqlPersisted
{
    /// <summary>
    ///This is a test class for database implementation of Favorites
    ///</summary>
    [TestClass]
    public class FavoritesTest : TestsLab
    {
        private const string IMAGE_FILE = ImageAssert.IMAGE_FILE;
        private int addedCount;
        private int updatedCount;
        private int deletedCount;

        private DbSet<DbFavorite> CheckFavorites { get { return this.CheckDatabase.Favorites; } }

        [TestInitialize]
        public void TestInitialize()
        {
            this.InitializeTestLab();
            this.PrimaryPersistence.Dispatcher.FavoritesChanged += new FavoritesChangedEventHandler(this.DispatcherFavoritesChanged);
        }

        [TestCleanup]
        public void TestClose()
        {
            this.ClearTestLab();
        }

        private void DispatcherFavoritesChanged(FavoritesChangedEventArgs args)
        {
            this.addedCount += args.Added.Count;
            this.deletedCount += args.Removed.Count;
            this.updatedCount += args.Updated.Count;
        }

        [TestMethod]
        public void AddTwoFavorites_AddPropertiesToDatabaseAndFiresEvent()
        {
            DbFavorite favorite = this.CreateTestFavorite();
            DbFavorite favorite2 = this.CreateTestFavorite();
            int before = this.CheckFavorites.Count();
            this.PrimaryFavorites.Add(favorite);
            this.PrimaryFavorites.Add(favorite2);

            int after = this.CheckFavorites.Count();
            string protocolProperties = this.CheckDatabase.GetProtocolPropertiesByFavorite(favorite.Id);
            IFavorite checkFavorite = this.SecondaryPersistence.Favorites.FirstOrDefault();

            Assert.AreNotEqual(before, after, -2, "Favorites didn't reach the database");
            Assert.IsTrue(!string.IsNullOrEmpty(protocolProperties), "Protocol properties are null");
            Assert.IsNotNull(checkFavorite.Security, "Security is null");
            Assert.IsNotNull(checkFavorite.Display, "Display is null");
            Assert.IsNotNull(checkFavorite.ExecuteBeforeConnect, "ExecuteBeforeConnect is null");
            Assert.AreEqual(2, this.addedCount, "Event wasn't delivered");
        }


        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void RdpAuthentication_SqlRoundTrip_PreservesExplicitPolicy(int level)
        {
            IFavorite favorite = this.CreateTestFavorite();
            var options = (RdpOptions)favorite.ProtocolProperties;
            options.Security.ServerAuthenticationLevel = level;
            options.Security.EnableTLSAuthentication = level == 2;
            this.PrimaryFavorites.Add(favorite);

            var reloaded = CreateSqlPersistence(TestConnectionManager.Instance);
            var restored = (RdpOptions)reloaded.Favorites.Single(f => f.Id == favorite.Id).ProtocolProperties;
            Assert.AreEqual(level, restored.Security.ServerAuthenticationLevel);
            Assert.AreEqual(level, restored.Security.EffectiveAuthenticationLevel);
        }

        [TestMethod]
        [DataRow(false, -1)]
        [DataRow(true, 2)]
        public void HistoricalRdpAuthentication_SqlReload_PreservesLegacyPolicy(bool tls, int expected)
        {
            var favorite = this.AddFavoriteToPrimaryPersistence();
            string legacy = "<RdpOptions><Security><EnableTLSAuthentication>" +
                (tls ? "true" : "false") + "</EnableTLSAuthentication></Security></RdpOptions>";
            this.CheckDatabase.UpdateFavoriteProtocolProperties(favorite.Id, legacy);

            var reloaded = CreateSqlPersistence(TestConnectionManager.Instance);
            var restored = (RdpOptions)reloaded.Favorites.Single(f => f.Id == ((IFavorite)favorite).Id).ProtocolProperties;
            Assert.AreEqual(-1, restored.Security.ServerAuthenticationLevel);
            Assert.AreEqual(expected, restored.Security.EffectiveAuthenticationLevel);
            Assert.AreEqual(600, restored.TimeOuts.ConnectionTimeout);
            Assert.IsFalse(restored.UserInterface.EnableCompression);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void UnloadedRdpOptions_SqlMetadataUpdate_PreservesStoredSettings(bool changeGroups)
        {
            IFavorite original = this.CreateTestFavorite();
            var options = (RdpOptions)original.ProtocolProperties;
            options.Security.ServerAuthenticationLevel = 1;
            options.TimeOuts.ConnectionTimeout = 123;
            options.UserInterface.EnableCompression = false;
            this.PrimaryFavorites.Add(original);

            var reloaded = CreateSqlPersistence(TestConnectionManager.Instance);
            var favorite = reloaded.Favorites.Single(f => f.Id == original.Id);
            // Do not access ProtocolProperties before editing unrelated metadata.
            favorite.Name = "Renamed favorite";
            if (changeGroups)
                reloaded.Favorites.UpdateFavorite(favorite, new List<IGroup> { reloaded.Factory.CreateGroup("Moved favorite") });
            else
                reloaded.Favorites.Update(favorite);

            var stored = CreateSqlPersistence(TestConnectionManager.Instance).Favorites.Single(f => f.Id == original.Id);
            Assert.AreEqual("Renamed favorite", stored.Name);
            if (changeGroups)
                Assert.IsTrue(stored.Groups.Any(g => g.Name == "Moved favorite"));
            var restored = (RdpOptions)stored.ProtocolProperties;
            Assert.AreEqual(1, restored.Security.ServerAuthenticationLevel);
            Assert.AreEqual(123, restored.TimeOuts.ConnectionTimeout);
            Assert.IsFalse(restored.UserInterface.EnableCompression);
        }

        [TestMethod]
        public void UnloadedRdpOptions_ExplicitReplacement_IsPersisted()
        {
            IFavorite original = this.AddFavoriteToPrimaryPersistence();
            var reloaded = CreateSqlPersistence(TestConnectionManager.Instance);
            var favorite = reloaded.Favorites.Single(f => f.Id == original.Id);
            var replacement = new RdpOptions();
            replacement.Security.ServerAuthenticationLevel = 1;
            replacement.TimeOuts.ConnectionTimeout = 234;
            favorite.ChangeProtocol(favorite.Protocol, replacement);
            Assert.AreSame(replacement, favorite.ProtocolProperties);
            reloaded.Favorites.Update(favorite);

            var stored = CreateSqlPersistence(TestConnectionManager.Instance).Favorites.Single(f => f.Id == original.Id);
            var restored = (RdpOptions)stored.ProtocolProperties;
            Assert.AreEqual(1, restored.Security.ServerAuthenticationLevel);
            Assert.AreEqual(234, restored.TimeOuts.ConnectionTimeout);
        }

        [TestMethod]
        public void ProtocolSaveFailure_RollsBackFavoriteMetadata()
        {
            IFavorite original = this.CreateTestFavorite();
            original.Name = "Original";
            ((RdpOptions)original.ProtocolProperties).Security.ServerAuthenticationLevel = 1;
            this.PrimaryFavorites.Add(original);

            // The test database is isolated. Reject only the protocol-properties UPDATE,
            // after the normal EF entity write has been attempted.
            this.CheckDatabase.Database.ExecuteSqlCommand(
                "CREATE TRIGGER dbo.Terminals_TestRejectProtocolProperties ON dbo.Favorites AFTER UPDATE AS " +
                "BEGIN IF UPDATE(ProtocolProperties) BEGIN ;THROW 51000, 'Injected protocol save failure', 1; END END");
            try
            {
                original.Name = "Changed";
                ((RdpOptions)original.ProtocolProperties).Security.ServerAuthenticationLevel = 2;
                using (var database = DatabaseConnections.CreateInstance())
                {
                    var changed = (DbFavorite)original;
                    database.Cache.AttachFavorite(changed);
                    database.Cache.MarkFavoriteAsModified(changed);
                    Assert.Throws<System.Exception>(() => database.SaveChanges());
                }
            }
            finally
            {
                this.CheckDatabase.Database.ExecuteSqlCommand("DROP TRIGGER dbo.Terminals_TestRejectProtocolProperties");
            }

            var stored = CreateSqlPersistence(TestConnectionManager.Instance).Favorites.Single(f => f.Id == original.Id);
            Assert.AreEqual("Original", stored.Name);
            Assert.AreEqual(1, ((RdpOptions)stored.ProtocolProperties).Security.ServerAuthenticationLevel);
        }

        [TestMethod]
        public void FavoriteGroupUpdate_ReportsNewGroupAfterTransaction()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            IGroup group = this.PrimaryFactory.CreateGroup("New group");
            int reports = 0;
            bool reportedInsideTransaction = false;
            this.PrimaryPersistence.Dispatcher.FavoritesChanged += args =>
            {
                if (args.Updated.Count != 0)
                    reportedInsideTransaction |= System.Transactions.Transaction.Current != null;
            };
            this.PrimaryPersistence.Dispatcher.GroupsChanged += args =>
            {
                if (args.Updated.Count != 0)
                    reportedInsideTransaction |= System.Transactions.Transaction.Current != null;
                if (args.Added.Any(g => g.Name == group.Name))
                {
                    reports++;
                    reportedInsideTransaction |= System.Transactions.Transaction.Current != null;
                }
            };

            this.PrimaryFavorites.UpdateFavorite(favorite, new List<IGroup> { group });

            Assert.AreEqual(1, reports);
            Assert.IsFalse(reportedInsideTransaction, "New group reported before transaction completion");
            Assert.IsTrue(this.CheckDatabase.Groups.Any(g => g.Name == group.Name));
            Assert.IsTrue(favorite.Groups.Any(g => g.Name == group.Name));
        }

        [TestMethod]
        public void FavoriteDelete_ReportsRemovalAfterTransaction()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            bool reportedInsideTransaction = false;
            this.PrimaryPersistence.Dispatcher.FavoritesChanged += args =>
            {
                if (args.Removed.Count != 0)
                    reportedInsideTransaction |= System.Transactions.Transaction.Current != null;
            };

            this.PrimaryFavorites.Delete(favorite);
            Assert.AreEqual(1, this.deletedCount);
            Assert.IsFalse(reportedInsideTransaction);
        }

        [DeploymentItem(IMAGE_FILE)]
        [TestMethod]
        public void RejectedFavoriteIconUpdate_ReportsPersistenceFailure()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            this.PrimaryFavorites.UpdateFavoriteIcon(favorite, IMAGE_FILE);
            this.CheckDatabase.Database.ExecuteSqlCommand(
                "CREATE TRIGGER dbo.Terminals_TestRejectFavoriteIcon ON dbo.Favorites AFTER UPDATE AS " +
                "BEGIN IF UPDATE(IconData) BEGIN ;THROW 51000, 'Injected icon update failure', 1; END END");
            try
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.PrimaryFavorites.Update(favorite));
            }
            finally
            {
                this.CheckDatabase.Database.ExecuteSqlCommand("DROP TRIGGER dbo.Terminals_TestRejectFavoriteIcon");
            }
            Assert.AreEqual(0, this.updatedCount);
        }

        [TestMethod]
        public void RejectedFavoriteAdd_ReportsPersistenceFailure()
        {
            IFavorite favorite = this.CreateTestFavorite();
            this.CheckDatabase.Database.ExecuteSqlCommand(
                "CREATE TRIGGER dbo.Terminals_TestRejectFavoriteInsert ON dbo.Favorites AFTER INSERT AS " +
                "BEGIN ;THROW 51000, 'Injected favorite insert failure', 1; END");
            try
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.PrimaryFavorites.Add(favorite));
            }
            finally
            {
                this.CheckDatabase.Database.ExecuteSqlCommand("DROP TRIGGER dbo.Terminals_TestRejectFavoriteInsert");
            }

            Assert.AreEqual(0, this.CheckFavorites.Count());
            Assert.AreEqual(0, this.addedCount);
        }

        [TestMethod]
        public void RejectedFavoriteUpdate_IsReportedWithoutReplay()
        {
            IFavorite original = this.CreateTestFavorite();
            original.Name = "Original";
            this.PrimaryFavorites.Add(original);

            this.CheckDatabase.Database.ExecuteSqlCommand(
                "CREATE TRIGGER dbo.Terminals_TestRejectFavoriteName ON dbo.Favorites AFTER UPDATE AS " +
                "BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE Name = 'Rejected') " +
                "BEGIN ;THROW 51000, 'Injected favorite update failure', 1; END END");
            try
            {
                original.Name = "Rejected";
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.PrimaryFavorites.Update(original));
            }
            finally
            {
                this.CheckDatabase.Database.ExecuteSqlCommand("DROP TRIGGER dbo.Terminals_TestRejectFavoriteName");
            }

            var stored = CreateSqlPersistence(TestConnectionManager.Instance).Favorites.Single(f => f.Id == original.Id);
            Assert.AreEqual("Original", stored.Name);
            Assert.AreEqual(0, this.updatedCount);
        }

        [TestMethod]
        public void RejectedFavoriteDelete_DoesNotReportRemoval()
        {
            IFavorite original = this.AddFavoriteToPrimaryPersistence();
            this.CheckDatabase.Database.ExecuteSqlCommand(
                "CREATE TRIGGER dbo.Terminals_TestRejectFavoriteDelete ON dbo.Favorites AFTER DELETE AS " +
                "BEGIN ;THROW 51000, 'Injected favorite delete failure', 1; END");
            try
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.PrimaryFavorites.Delete(original));
            }
            finally
            {
                this.CheckDatabase.Database.ExecuteSqlCommand("DROP TRIGGER dbo.Terminals_TestRejectFavoriteDelete");
            }

            Assert.IsTrue(CreateSqlPersistence(TestConnectionManager.Instance).Favorites.Any(f => f.Id == original.Id));
            Assert.IsTrue(this.PrimaryFavorites.Any(f => f.Id == original.Id));
            Assert.AreEqual(0, this.deletedCount);
        }

        [TestMethod]
        public void RetiredVmrc_NewFavorite_IsRejectedBeforeDatabaseInsert()
        {
            DbFavorite favorite = this.CreateTestFavorite();
            favorite.ChangeProtocol("VMRC", new EmptyOptions());
            Assert.ThrowsExactly<System.NotSupportedException>(() => this.PrimaryFavorites.Add(favorite));
            Assert.AreEqual(0, this.CheckFavorites.Count());
        }

        [TestMethod]
        public void RetiredVmrc_RowAndOptionsSurviveActiveFavoriteChanges()
        {
            DbFavorite retired = this.AddFavoriteToPrimaryPersistence();
            var stored = this.CheckFavorites.Single(f => f.Id == retired.Id);
            stored.Protocol = "VMRC";
            this.CheckDatabase.SaveChanges();

            const string legacyOptions = "<VMRCOptions><AdministratorMode>true</AdministratorMode><ReducedColorsMode>true</ReducedColorsMode></VMRCOptions>";
            this.CheckDatabase.UpdateFavoriteProtocolProperties(retired.Id, legacyOptions);

            // The unsupported favorite is filtered from the active view, never deleted or converted.
            SqlPersistence reloaded = TestsLab.CreateSqlPersistence(TestConnectionManager.Instance);
            Assert.IsFalse(reloaded.Favorites.Any(f => f.Protocol == "VMRC"));

            DbFavorite active = this.CreateTestFavorite();
            active.Name = "ActiveRdp";
            this.PrimaryFavorites.Add(active);
            Assert.AreEqual("VMRC", this.CheckFavorites.Single(f => f.Id == retired.Id).Protocol);
            Assert.AreEqual(legacyOptions, this.CheckDatabase.GetProtocolPropertiesByFavorite(retired.Id));
        }

        [TestMethod]
        public void DisabledRas_RowAndOptionsSurviveActiveFavoriteChanges()
        {
            DbFavorite retired = this.AddFavoriteToPrimaryPersistence();
            var stored = this.CheckFavorites.Single(f => f.Id == retired.Id);
            var first = new DbGroup { Name = "Legacy RAS first" };
            var second = new DbGroup { Name = "Legacy RAS second" };
            first.Favorites.Add(stored);
            second.Favorites.Add(stored);
            this.CheckDatabase.Groups.Add(first);
            this.CheckDatabase.Groups.Add(second);
            stored.Protocol = "RAS";
            this.CheckDatabase.SaveChanges();

            const string legacyOptions = "<RASOptions><LegacyPhonebookEntry>Example VPN</LegacyPhonebookEntry></RASOptions>";
            this.CheckDatabase.UpdateFavoriteProtocolProperties(retired.Id, legacyOptions);

            // The unsupported favorite is filtered from the active view, never deleted or converted.
            SqlPersistence reloaded = TestsLab.CreateSqlPersistence(TestConnectionManager.Instance);
            Assert.IsFalse(reloaded.Favorites.Any(f => f.Protocol == "RAS"));

            DbFavorite active = this.CreateTestFavorite();
            active.Name = "ActiveRdp";
            this.PrimaryFavorites.Add(active);
            Assert.AreEqual("RAS", this.CheckFavorites.Single(f => f.Id == retired.Id).Protocol);
            Assert.AreEqual(legacyOptions, this.CheckDatabase.GetProtocolPropertiesByFavorite(retired.Id));
            var memberships = this.CheckDatabase.Groups.AsNoTracking()
                .Where(group => group.Favorites.Any(favorite => favorite.Id == retired.Id))
                .Select(group => group.Id).ToArray();
            CollectionAssert.AreEquivalent(new[] { first.Id, second.Id }, memberships);
        }

        [TestMethod]
        public void StoredFavorite_Delete_RemovesFromDatabaseTablesAndFiresEvent()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            // force the password to be stored to ensure
            ((IFavorite)favorite).Security.EncryptedPassword = VALIDATION_VALUE;
            this.PrimaryFavorites.Update(favorite);
            this.PrimaryFavorites.Delete(favorite);

            int after = this.CheckFavorites.Count();
            Assert.AreEqual(0, after, "Favorite wasn't deleted");
            int displayOptions = this.CheckDatabase.DisplayOptions.Count();
            Assert.AreEqual(0, displayOptions, "DisplayOptions wasn't deleted");
            int security = this.CheckDatabase.Security.Count();
            Assert.AreEqual(0, security, "Security wasn't deleted");
            int execute = this.CheckDatabase.BeforeConnectExecute.Count();
            Assert.AreEqual(0, execute, "BeforeConnectExecute wasn't deleted");
            int credentialBase = this.CheckDatabase.CredentialBase.Count();
            Assert.AreEqual(0, credentialBase, "CredentialBase wasn't deleted");
            Assert.AreEqual(1, this.deletedCount, "Event wasn't delivered");
        }

        [TestMethod]
        public void VNCFavorite_Update_SavesPropertiesToDatabaseAndFiresEvents()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            TestConnectionManager.Instance.ChangeProtocol(favorite, VncConnectionPlugin.VNC);
            favorite.Display.Colors = Terminals.Colors.Bits24;
            this.PrimaryFavorites.Update(favorite);

            IFavorite target = this.SecondaryFavorites.FirstOrDefault();
            Assert.IsTrue(target.Protocol == VncConnectionPlugin.VNC, "Protocol wasn't updated");
            Assert.IsTrue(target.Display.Colors == Terminals.Colors.Bits24, "Colors property wasn't updated");

            // Because of dynamic loading, types compare is not possible.
            var testOptions = target.ProtocolProperties.GetType().FullName;
            Assert.AreEqual("Terminals.Data.VncOptions", testOptions, "Protocol properties weren't updated");
            Assert.AreEqual(1, this.updatedCount, "Event wasn't delivered");
        }

        /// <summary>
        /// Checks if Security is properly saved, if not saved in previous commit, 
        /// because this property is initialized using lazy loading
        /// </summary>
        [TestMethod]
        public void UpdateFavoriteThreeTimes_FiresEventsAndStoresSecurity()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            // first time change nothing to ensure, that dummy update doesn't fail.
            // EF Security.CachedCredentials property is still null.
            this.PrimaryFavorites.Update(favorite);
            var guarded = new GuardedSecurity(this.PrimaryPersistence, favorite.Security);

            // now assign new values to security and commit it as newly added, should not fail
            guarded.UserName = VALIDATION_VALUE;
            this.PrimaryFavorites.Update(favorite);
            // try again to ensure, that second update also doesn't fail.
            guarded.UserName = VALIDATION_VALUE_B;
            this.PrimaryFavorites.Update(favorite);

            IFavorite target = this.SecondaryFavorites.FirstOrDefault();
            Assert.AreEqual(VALIDATION_VALUE_B, guarded.UserName, "Protocol properties weren't updated");
            Assert.AreEqual(3, this.updatedCount, "Event wasn't delivered");
        }

        [TestMethod]
        public void AssignGroupToStoredFavorite_Update_SavesToDatabase()
        {
            IFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            IGroup groupToDelete = this.PrimaryFactory.CreateGroup("TestGroupToDelete");
            this.PrimaryPersistence.Groups.Add(groupToDelete);
            this.PrimaryFavorites.UpdateFavorite(favorite, new List<IGroup> { groupToDelete });
            IGroup groupToAdd = this.PrimaryFactory.CreateGroup("TestGroupToAdd");
            this.PrimaryFavorites.UpdateFavorite(favorite, new List<IGroup> { groupToAdd });

            DbFavorite checkFavorite = this.CheckFavorites.Include(f => f.Groups).FirstOrDefault();
            Assert.AreEqual(1, checkFavorite.Groups.Count, "Child group is missing");
            IGroup group = checkFavorite.Groups.FirstOrDefault();
            Assert.IsTrue(group.Name == "TestGroupToAdd", "wrong merge of groups");
            int targetGroupsCount = this.CheckDatabase.Groups.Count();
            Assert.AreEqual(2, targetGroupsCount, "Groups count was changed");
            Assert.AreEqual(2, this.updatedCount, "Event wasn't delivered");
        }

        [DeploymentItem(IMAGE_FILE)]
        [TestMethod]
        public void UpdateFavoriteIcon_StoresIconToDatabase()
        {
            IFavorite favorite = this.CreateTestFavorite();
            // try to access on not saved favorite
            this.PrimaryFavorites.Add(favorite);

            this.PrimaryFavorites.UpdateFavoriteIcon(favorite, IMAGE_FILE);
            this.PrimaryFavorites.Update(favorite);
            Image favoriteIcon = this.PrimaryFavorites.LoadFavoriteIcon(favorite);

            DbFavorite checkFavorite = this.CheckFavorites.FirstOrDefault();

            Assert.IsNotNull(favoriteIcon, "Icon wasn't assigned successfully");
            var loadedIcon = this.SecondaryFavorites.LoadFavoriteIcon(checkFavorite);
            Assert.IsNotNull(loadedIcon, "Icon didn't reach the database");
            ImageAssert.EqualsToExpectedIcon(this.TestContext.DeploymentDirectory, favoriteIcon);
            // Verify the stored value round-trips through a second persistence instance.
            ImageAssert.EqualsToExpectedIcon(this.TestContext.DeploymentDirectory, loadedIcon);
        }

        [DeploymentItem(IMAGE_FILE)]
        [TestMethod]
        public void UpdateFavoriteIcon_DoesntFireFavoriteUpdate()
        {
            IFavorite favorite = this.CreateTestFavorite();
            this.PrimaryFavorites.Add(favorite);
            int updatesCount = 0;
            this.PrimaryPersistence.Dispatcher.FavoritesChanged += args => updatesCount++;

            this.PrimaryFavorites.UpdateFavoriteIcon(favorite, IMAGE_FILE);
   
            Assert.AreEqual(0, updatesCount, FilePersisted.FavoritesTest.UPDATE_ICON_MESSAGE);
        }

        [DeploymentItem(IMAGE_FILE)]
        [TestMethod]
        public void UpdateFavoriteIcon_DoesntStoreIconToDatabase()
        {
            IFavorite favorite = this.CreateTestFavorite();
            this.PrimaryFavorites.Add(favorite);

            this.PrimaryFavorites.UpdateFavoriteIcon(favorite, IMAGE_FILE);

            IFavorite loaded = this.SecondaryFavorites.First();
            Image loadedIcon = this.SecondaryFavorites.LoadFavoriteIcon(loaded);
            string deploymentDirectory = this.TestContext.DeploymentDirectory;
            ImageAssert.DoesntEqualsExpectedIcon(deploymentDirectory, loadedIcon);
        }

        [TestMethod]
        public void VNCProtocolToRdp_ChangeProtocol_AllowesUpdatesRdpSecurity()
        {
            IFavorite favorite = this.CreateTestFavorite();
            // now it has RdpOptions
            TestConnectionManager.Instance.ChangeProtocol(favorite, VncConnectionPlugin.VNC);
            this.PrimaryFavorites.Update(favorite);
            FilePersisted.FavoritesTest.AssertRdpSecurity(this.PrimaryPersistence, favorite);
        }

        [TestMethod]
        public void RdpOnlyPlugin_LoadFavorites_DoesntLoadVnc()
        {
            this.AddFavoriteToPrimaryPersistence();
            var vncFavorite = this.CreateTestFavorite();
            vncFavorite.Name = "VncFavorite";
            TestConnectionManager.Instance.ChangeProtocol(vncFavorite,VncConnectionPlugin.VNC);
            this.PrimaryFavorites.Add(vncFavorite);

            ConnectionManager rdpOnlyManager = TestConnectionManager.CreateRdpOnlyManager();
            var rdpOnlyPersistence = CreateSqlPersistence(rdpOnlyManager);
            bool containsVnc = rdpOnlyPersistence.Favorites.Any(f => f.Protocol == VncConnectionPlugin.VNC);
            Assert.IsFalse(containsVnc, "Even the vnc favorites remain the database, we cant control them without plugin.");
        }
    }
}
