using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Common.Connections;
using Terminals.Connections;
using Terminals.Connections.Rdp;
using Terminals.Connections.VNC;
using Terminals.Data;
using Terminals.Data.Credentials;
using Tests.Connections;
using Tests.Helpers;

namespace Tests.FilePersisted
{
    [TestClass]
    public class FavoritesTest : FilePersistedTestLab
    {
        internal const string UPDATE_ICON_MESSAGE = "Favorite update has to be reported only once during save of favorite.";

        private const string VNCFAVORITE_NAME = "FavoriteVnc";

        private Guid addedFavoriteId;
        private Guid updatedFavoriteId;
        private Guid deletedFavoriteId;
        private Guid addedGroupId;
        private Guid updatedGroupId;
        private Guid deletedGroupId;

        public TestContext TestContext { get; set; }

        [TestMethod]
        public void Reload_UpdatesExistingFavoriteAndGroupProperties()
        {
            var pair = this.AddFavoriteWithGroup("Original group");
            var parent = this.AddNewGroup("Parent");
            var secondary = CreateFilePersistence();
            var existing = secondary.Favorites.Single();
            var existingGroup = secondary.Groups["Original group"];
            pair.Item1.Name = "Changed favorite";
            pair.Item1.ServerName = "changed.example";
            this.Favorites.Update(pair.Item1);
            pair.Item2.Name = "Changed group";
            pair.Item2.Parent = parent;
            this.Persistence.Groups.Update(pair.Item2);

            secondary.ReloadAfterLegacyHttpMigration();

            Assert.AreSame(existing, secondary.Favorites.Single());
            Assert.AreSame(existingGroup, secondary.Groups["Changed group"]);
            Assert.AreEqual("Changed favorite", existing.Name);
            Assert.AreEqual("changed.example", existing.ServerName);
            Assert.AreEqual("Parent", existingGroup.Parent.Name);
            Assert.AreSame(existing, existingGroup.Favorites.Single());
        }

        [TestMethod]
        public void LockedFavoritesFile_ImmediateUpdate_DoesNotReportSuccess()
        {
            var favorite = this.AddFavorite("Original");
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            int updates = 0;
            this.Persistence.Dispatcher.FavoritesChanged += args => updates += args.Updated.Count;
            favorite.Name = "Edited";
            using (var locked = System.IO.File.Open(path, System.IO.FileMode.Open,
                System.IO.FileAccess.Read, System.IO.FileShare.None))
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.Favorites.Update(favorite));
            }
            Assert.AreEqual(0, updates);
            this.Favorites.Update(favorite);
            Assert.AreEqual(1, updates);
        }

        [TestMethod]
        public void LockedCredentialsFile_ReportsFailureAndAllowsRetry()
        {
            var credentials = this.Persistence.Credentials;
            var credential = this.Persistence.Factory.CreateCredentialSet();
            credential.Name = "Original";
            credentials.Add(credential);
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Credentials;
            byte[] original = System.IO.File.ReadAllBytes(path);
            credential.Name = "Edited";
            using (var locked = System.IO.File.Open(path, System.IO.FileMode.Open,
                System.IO.FileAccess.Read, System.IO.FileShare.None))
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => credentials.Update(credential));
            }
            CollectionAssert.AreEqual(original, System.IO.File.ReadAllBytes(path));
            credentials.Update(credential);
            Assert.AreEqual("Edited", CreateFilePersistence().Credentials.Single(c => c.Id == credential.Id).Name);
        }

        [TestMethod]
        public void MalformedCredentialsFile_PreventsInitializationAndOverwrite()
        {
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Credentials;
            byte[] original = System.IO.File.ReadAllBytes(path);
            try
            {
                System.IO.File.WriteAllText(path, "<Credentials");
                var failed = CreateNotInitializedFilePersistence(new TestFileWatch(), TestConnectionManager.Instance);
                Assert.IsFalse(failed.Initialize());
                var credential = failed.Factory.CreateCredentialSet();
                credential.Name = "New";
                Assert.ThrowsExactly<PersistenceOperationException>(() => failed.Credentials.Add(credential));
                Assert.AreEqual("<Credentials", System.IO.File.ReadAllText(path));
            }
            finally
            {
                System.IO.File.WriteAllBytes(path, original);
            }
        }

        [TestMethod]
        public void LockedFavoritesFile_Update_ReportsFailureAndAllowsRetry()
        {
            var favorite = this.AddFavorite("Original");
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            byte[] original = System.IO.File.ReadAllBytes(path);
            favorite.Name = "Edited";
            using (var locked = System.IO.File.Open(path, System.IO.FileMode.Open,
                System.IO.FileAccess.Read, System.IO.FileShare.None))
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.Favorites.Update(favorite));
            }

            CollectionAssert.AreEqual(original, System.IO.File.ReadAllBytes(path));
            this.Favorites.Update(favorite);
            Assert.AreEqual("Edited", CreateFilePersistence().Favorites.Single().Name);
        }

        [TestMethod]
        public void LockedFavoritesFile_BatchFailure_DiscardsDelayedNotifications()
        {
            var favorite = this.AddFavorite("Original");
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            int added = 0;
            int updated = 0;
            this.Persistence.Dispatcher.FavoritesChanged += args =>
            {
                added += args.Added.Count;
                updated += args.Updated.Count;
            };

            this.Persistence.StartDelayedUpdate();
            this.AddFavorite("Pending");
            using (var locked = System.IO.File.Open(path, System.IO.FileMode.Open,
                System.IO.FileAccess.Read, System.IO.FileShare.None))
            {
                Assert.ThrowsExactly<PersistenceOperationException>(() => this.Persistence.SaveAndFinishDelayedUpdate());
            }

            Assert.AreEqual(0, added);
            Assert.AreEqual(0, updated);
            Assert.AreEqual(1, CreateFilePersistence().Favorites.Count());
            favorite.Name = "Retry";
            this.Favorites.Update(favorite);
            Assert.AreEqual(0, added);
            Assert.AreEqual(1, updated);
            Assert.AreEqual("Retry", CreateFilePersistence().Favorites.Single(f => f.Id == favorite.Id).Name);
        }

        [TestMethod]
        public void MalformedFavoritesFile_Initialize_ReportsFailureWithoutReplacingFile()
        {
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            const string malformed = "<Favorites";
            System.IO.File.WriteAllText(path, malformed);
            var persistence = CreateNotInitializedFilePersistence(new TestFileWatch(), TestConnectionManager.Instance);

            Assert.IsFalse(persistence.Initialize());
            Assert.AreEqual(malformed, System.IO.File.ReadAllText(path));
        }

        [TestMethod]
        public void MalformedFavoritesFile_Reload_PreservesExistingFavoritesAndBlocksSave()
        {
            var original = this.AddFavorite("Existing");
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            const string malformed = "<Favorites";
            System.IO.File.WriteAllText(path, malformed);
            this.Persistence.ReloadAfterLegacyHttpMigration();

            Assert.AreEqual(original.Id, this.Favorites.Single().Id);
            original.Name = "Edited";
            Assert.ThrowsExactly<PersistenceOperationException>(() => this.Favorites.Update(original));
            Assert.AreEqual(malformed, System.IO.File.ReadAllText(path));
        }

        [TestMethod]
        public void FavoritesFile_RestoredAfterFailedReload_AllowsSavingAgain()
        {
            var original = this.AddFavorite("Existing");
            string path = Terminals.Configuration.Settings.Instance.FileLocations.Favorites;
            byte[] valid = System.IO.File.ReadAllBytes(path);
            System.IO.File.WriteAllText(path, "<Favorites");
            this.Persistence.ReloadAfterLegacyHttpMigration();

            System.IO.File.WriteAllBytes(path, valid);
            this.Persistence.ReloadAfterLegacyHttpMigration();
            var restored = this.Favorites.Single();
            restored.Name = "Edited after recovery";
            this.Favorites.Update(restored);
            Assert.AreEqual("Edited after recovery", CreateFilePersistence().Favorites.Single().Name);
        }

        [DeploymentItem(ImageAssert.IMAGE_FILE)]
        [TestMethod]
        public void CustomIcon_UpdateFavoriteIcon_ChangesIconImage()
        {
            var favorite = this.UpdateFavoriteIcon();
            Image favoriteIcon = this.Favorites.LoadFavoriteIcon(favorite);
            ImageAssert.EqualsToExpectedIcon(this.TestContext.DeploymentDirectory, favoriteIcon);
        }

        private IFavorite UpdateFavoriteIcon()
        {
            var favorite = this.AddFavorite();
            this.Favorites.UpdateFavoriteIcon(favorite, ImageAssert.IMAGE_FILE);
            return favorite;
        }

        [TestMethod]
        public void RetiredVmrc_AddFavorite_IsRejected()
        {
            IFavorite favorite = this.Persistence.Factory.CreateFavorite();
            favorite.ChangeProtocol("VMRC", new EmptyOptions());
            Assert.ThrowsExactly<NotSupportedException>(() => this.Favorites.Add(favorite));
            Assert.IsFalse(this.Favorites.Any(f => f.Protocol == "VMRC"));
        }

        [TestMethod]
        public void DisabledPlugins_LoadFavorites_ReturnsOnlyAvailableProtocols()
        {
            this.AddVncRdpFavorites();
            FilePersistence limitedPersistence = CreateLimitedPersistence();
            bool areRdpOnly = limitedPersistence.Favorites.All(f => f.Protocol == KnownConnectionConstants.RDP);
            Assert.IsTrue(areRdpOnly, "Persistence should filter protocol types, which is not able to handle.");
        }

        [TestMethod]
        public void DisabledPlugins_SaveFavorites_UnknownProtocolsArePreserved()
        {
            this.AddVncRdpFavorites();
            FilePersistence limitedPersistence = CreateLimitedPersistence();
            var favorite = limitedPersistence.Favorites.First();
            favorite.Notes = "irrelevant change";
            limitedPersistence.Favorites.Update(favorite);
            var secondary = CreateFilePersistence();
            bool keepsUnknown = secondary.Favorites.Any(f => f.Protocol == "VNC");
            Assert.IsTrue(keepsUnknown, "Persistence is not able to serialize unknown protocols.");
        }

        private void AddVncRdpFavorites()
        {
            this.AddFavorite("FavoriteRDP");
            var favoriteVnc = this.AddFavorite(VNCFAVORITE_NAME);
            TestConnectionManager.Instance.ChangeProtocol(favoriteVnc, "VNC");
            this.Favorites.Update(favoriteVnc);
        }

        private static FilePersistence CreateLimitedPersistence()
        {
            ConnectionManager limited = TestConnectionManager.CreateRdpOnlyManager();
            return CreateFilePersistence(limited);
        }

        [DeploymentItem(ImageAssert.IMAGE_FILE)]
        [TestMethod]
        public void CustomIcon_UpdateFavoriteIcon_DoesntSaveFavorite()
        {
            var favorite = this.AddFavorite();
            this.Favorites.UpdateFavoriteIcon(favorite, ImageAssert.IMAGE_FILE);
            FilePersistence secondaryPersistence = CreateFilePersistence();
            IFavorite checkfavorite = secondaryPersistence.Favorites.FirstOrDefault();
            Image favoriteIcon = secondaryPersistence.Favorites.LoadFavoriteIcon(checkfavorite);

            string testDeploymentDir = this.TestContext.DeploymentDirectory;
            ImageAssert.DoesntEqualsExpectedIcon(testDeploymentDir, favoriteIcon);
        }

        [DeploymentItem(ImageAssert.IMAGE_FILE)]
        [TestMethod]
        public void CustomIcon_UpdateFavoriteIcon_DoesntReportFavoriteUpdated()
        {
            var favorite = this.AddFavorite();
            var favorites = this.Persistence.Favorites;
            int updateCount = 0;
            this.Persistence.Dispatcher.FavoritesChanged += args => updateCount++;
            favorites.UpdateFavoriteIcon(favorite, ImageAssert.IMAGE_FILE);
            Assert.AreEqual(0, updateCount, UPDATE_ICON_MESSAGE);
        }

        /// <summary>
        /// Notes property can store special characters, so it is Base64 encoded.
        /// </summary>
        [TestMethod]
        public void LocalizedNotes_SaveLoad_LoadsAssignedValue()
        {
            IFavorite favorite = this.AddFavorite();
            const string SPECIAL_CHARACTERS = "čočka\r\nčočka"; // some example special characters
            favorite.Notes = SPECIAL_CHARACTERS;
            this.Favorites.Update(favorite);
            IFavorite checkfavorite = LoadFavoriteFromSecondaryPersistence();
            Assert.AreEqual(SPECIAL_CHARACTERS, checkfavorite.Notes, "favorite notes were not saved properly");
        }

        private static IFavorite LoadFavoriteFromSecondaryPersistence()
        {
            FilePersistence secondaryPersistence = CreateFilePersistence();
            return secondaryPersistence.Favorites.FirstOrDefault();
        }

        /// <summary>
        /// Checks, if we are still able to manipulate passwords after protocol update.
        /// This is a special case for RdpOptions, which need persistence to handle Gateway credentials
        /// </summary>
        [TestMethod]
        public void VNCProtocolToRdp_ChangeProtocol_AllowesUpdatesRdpSecurity()
        {
            IFavorite favorite = this.AddFavorite();
            // now it has RdpOptions
            TestConnectionManager.Instance.ChangeProtocol(favorite, VncConnectionPlugin.VNC);
            this.Favorites.Update(favorite);
            AssertRdpSecurity(this.Persistence, favorite);
        }

        /// <summary>
        /// Checks, if Gateway has still assigned persistence security, to be able work with passwords.
        /// </summary>
        internal static void AssertRdpSecurity(IPersistence persistence, IFavorite favorite)
        {
            TestConnectionManager.Instance.ChangeProtocol(favorite, KnownConnectionConstants.RDP);
            var rdpOptions = favorite.ProtocolProperties as RdpOptions;
            
            var guarded = new GuardedSecurity(persistence, rdpOptions.TsGateway.Security);
            guarded.Password = "aaa"; // shouldn't fail
        }

        /// <summary>
        /// Focus on both favorites changes (add, remove, delete) and group memberschip changes.
        /// </summary>
        [TestMethod]
        public void FavoritesAndGroupsReload_ReportsAllEvents()
        {
            IFavorite favToRemove = this.AddFavorite();
            IGroup groupToRemove = this.AddNewGroup("GroupToRemove");
            // not connected each other
            Tuple<IFavorite, IGroup> toRemove = new Tuple<IFavorite, IGroup>(favToRemove, groupToRemove);
            Tuple<IFavorite, IGroup> toUpdate = this.AddFavoriteWithGroup("GroupToUpdate");
            
            var testFileWatch = new TestFileWatch();
            var secondaryPersistence = this.InitializeSecondaryPersistence(testFileWatch);

            //do the next steps ot be able serialize otherwise paraller work of persistences refresh and dont relay on OS file changes
            //1. kick off the file changed event in background thread to let the secondary persistence reload in parallel
            ThreadPool.QueueUserWorkItem(new WaitCallback((state) => testFileWatch.FireFileChanged()));

            //2. do the changes in primary persistence, this is not noticed in secondary persistence yet
            Tuple<IFavorite, IGroup> added = this.UpdatePrimaryPersistenceFavorites(toUpdate, toRemove);

            testFileWatch.ObservationWatch.Set(); // signal secondary persistence, that changes are ready to reload

            //3. wait till secondary persistence is done with reload 
            testFileWatch.ReleaseWatch.WaitOne(6000);

            //4. assert the results in secondary persistence
            int secondaryFavoritesCount = secondaryPersistence.Favorites.Count();
            Assert.AreEqual(2, secondaryFavoritesCount); // one updated and one added
            Assert.AreEqual(this.addedFavoriteId, added.Item1.Id, "Didnt receive favorite add event");
            Assert.AreEqual(this.updatedFavoriteId, toUpdate.Item1.Id, "Didnt receive favorite update event");
            Assert.AreEqual(this.deletedFavoriteId, toRemove.Item1.Id, "Didnt receive favorite removed event");
            int secondaryGroupsCount = secondaryPersistence.Groups.Count();
            Assert.AreEqual(2, secondaryGroupsCount); // one updated and one added
            Assert.AreEqual(this.addedGroupId, ((Group)added.Item2).Id, "Didnt receive group added event");
            Assert.AreEqual(this.deletedGroupId, ((Group)toRemove.Item2).Id, "Didnt receive group removed event");
            Assert.AreEqual(this.updatedGroupId, ((Group)toUpdate.Item2).Id, "Didnt receive group updated event");
        }

        private FilePersistence InitializeSecondaryPersistence(TestFileWatch testFileWatch)
        {
            FilePersistence secondaryPersistence = CreateFilePersistence(testFileWatch);
            secondaryPersistence.Dispatcher.FavoritesChanged += this.DispatcherOnFavoritesChanged;
            secondaryPersistence.Dispatcher.GroupsChanged += this.DispatcherOnGroupsChanged;
            return secondaryPersistence;
        }

        private void DispatcherOnFavoritesChanged(FavoritesChangedEventArgs args)
        {
            if (args.Added.Count == 1)
                this.addedFavoriteId = args.Added[0].Id;
            if (args.Removed.Count == 1)
                this.deletedFavoriteId = args.Removed[0].Id;
            if (args.Updated.Count == 1)
                this.updatedFavoriteId = args.Updated[0].Id;
        }

        private void DispatcherOnGroupsChanged(GroupsChangedArgs args)
        {
            if (args.Added.Count == 1)
                this.addedGroupId = ((Group)args.Added[0]).Id;
            if (args.Removed.Count == 1)
                this.deletedGroupId = ((Group)args.Removed[0]).Id;
            if (args.Updated.Count == 1)
                this.updatedGroupId = ((Group)args.Updated[0]).Id;
        }

        private Tuple<IFavorite, IGroup> UpdatePrimaryPersistenceFavorites(Tuple<IFavorite, IGroup> toUpdate,
            Tuple<IFavorite, IGroup> toRemove)
        {
            var favoriteToUpdate = toUpdate.Item1;
            favoriteToUpdate.Name = "some other value";
            // simulates group update by removing its favorite
            this.Favorites.UpdateFavorite(favoriteToUpdate, new List<IGroup>());
            this.Favorites.Delete(toRemove.Item1);
            this.Persistence.Groups.Delete(toRemove.Item2);
            Tuple<IFavorite, IGroup> added = this.AddFavoriteWithGroup("GroupToAdd");
            return added;
        }
    }
}
