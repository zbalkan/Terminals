using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Drawing;
using System.Linq;
using System.Transactions;
using Terminals.Connections;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL persisted favorites container
    /// </summary>
    internal class Favorites : IFavorites, IEnumerable<DbFavorite>
    {
        private readonly Groups groups;

        private readonly StoredCredentials credentials;

        private readonly DataDispatcher dispatcher;
        private readonly EntitiesCache<DbFavorite> cache = new EntitiesCache<DbFavorite>();

        private List<DbFavorite> Cached
        {
            get { return this.cache.ToList(); }
        }

        private bool isLoaded;

        private readonly FavoritesBatchActions batchActions;

        private readonly ConnectionManager connectionManager;

        private readonly DbFavoriteImagesStore favoriteIcons;

        internal Favorites(SqlPersistence persistence, Groups groups, StoredCredentials credentials,
            ConnectionManager connectionManager, FavoriteIcons favoriteIcons)
        {
            this.groups = groups;
            this.credentials = credentials;
            this.dispatcher = persistence.Dispatcher;
            this.connectionManager = connectionManager;
            this.favoriteIcons = new DbFavoriteImagesStore(favoriteIcons);
            this.batchActions = new FavoritesBatchActions(this, this.cache, persistence);
        }

        IFavorite IFavorites.this[Guid favoriteId]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(favorite => favorite.Guid == favoriteId);
            }
        }

        IFavorite IFavorites.this[string favoriteName]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(favorite =>
                            favorite.Name.Equals(favoriteName, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(IFavorite favorite)
        {
            var favoritesToAdd = new List<IFavorite> { favorite };
            this.Add(favoritesToAdd);
        }

        public void Add(List<IFavorite> favorites)
        {
            // Reject unsupported additions before starting database work or modifying the cache.
            if (favorites.Any(favorite => string.Equals(favorite.Protocol, "VMRC", StringComparison.OrdinalIgnoreCase)))
                throw new NotSupportedException("Creating new Microsoft Virtual Server VMRC favorites is no longer supported.");

            try
            {
                this.TryAdd(favorites);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to add favorite to database.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to add favorite to database.", exception);
            }
        }

        private void TryAdd(List<IFavorite> favorites)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                List<DbFavorite> toAdd = favorites.Cast<DbFavorite>().ToList();
                database.AddAll(toAdd);
                this.UpdateIconInDatabase(database, toAdd);
                database.SaveImmediatelyIfRequested();
                database.Cache.DetachAll(toAdd);
                this.cache.Add(toAdd);
                this.dispatcher.ReportFavoritesAdded(favorites);
            }
        }

        private void UpdateIconInDatabase(Database database, List<DbFavorite> favorites)
        {
            foreach (DbFavorite toUpdate in favorites)
            {
                this.favoriteIcons.UpdateImageInDatabase(toUpdate, database);
            }
        }

        public void Update(IFavorite favorite)
        {
            try
            {
                this.TryUpdateFavorite(favorite);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to update favorite in database", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to update favorite in database", exception);
            }
        }

        private void TryUpdateFavorite(IFavorite favorite)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                var toUpdate = favorite as DbFavorite;
                database.Cache.AttachFavorite(toUpdate);
                bool saved = this.TrySaveFavoriteUpdate(toUpdate, database);
                this.ReportFavoriteUpdate(toUpdate, saved);
            }
        }

        public void UpdateFavorite(IFavorite favorite, List<IGroup> newGroups)
        {
            try
            {
                List<IGroup> addedGroups;
                List<IGroup> changedGroups;
                bool saved;
                using (var transaction = new TransactionScope())
                {
                    // do it in transaction, because here we do more things at once
                    saved = this.TryUpdateFavorite(favorite, newGroups, out addedGroups, out changedGroups);
                    transaction.Complete();
                }
                this.groups.CacheCommittedGroups(addedGroups);
                foreach (DbGroup group in changedGroups)
                    group.ReleaseFavoriteIds();
                this.dispatcher.ReportGroupsAdded(addedGroups);
                this.dispatcher.ReportGroupsUpdated(changedGroups);
                this.ReportFavoriteUpdate((DbFavorite)favorite, saved);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to update favorite and its groups in database.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to update favorite and its groups in database.", exception);
            }
        }

        private bool TryUpdateFavorite(IFavorite favorite, List<IGroup> newGroups,
            out List<IGroup> addedGroups, out List<IGroup> changedGroups)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                var toUpdate = favorite as DbFavorite;
                database.Cache.AttachFavorite(toUpdate);
                addedGroups = database.AddToDatabase(newGroups);
                // commit newly created groups, otherwise we cant add into them
                database.SaveImmediatelyIfRequested();
                changedGroups = UpdateGroupsMembership(database, toUpdate, newGroups);
                database.SaveImmediatelyIfRequested();
                return this.TrySaveFavoriteUpdate(toUpdate, database);
            }
        }

        private static List<IGroup> UpdateGroupsMembership(Database database, DbFavorite favorite, List<IGroup> newGroups)
        {
            var currentGroups = ((IFavorite)favorite).Groups;
            List<IGroup> redundantGroups = ListsHelper.GetMissingSourcesInTarget(currentGroups, newGroups);
            List<IGroup> missingGroups = ListsHelper.GetMissingSourcesInTarget(newGroups, currentGroups);
            // Do not change membership caches or notify subscribers before the transaction commits.
            foreach (DbGroup group in missingGroups)
                database.InsertFavoritesInGroup(favorite.Id, group.Id);
            foreach (DbGroup group in redundantGroups)
                database.DeleteFavoritesInGroup(favorite.Id, group.Id);
            return missingGroups.Concat(redundantGroups).ToList();
        }

        private bool TrySaveFavoriteUpdate(DbFavorite toUpdate, Database database)
        {
            try
            {
                this.SaveFavoriteUpdate(database, toUpdate);
            }
            catch (DbUpdateConcurrencyException)
            {
                try
                {
                    database.RefreshEntity(toUpdate);
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
                this.SaveFavoriteUpdate(database, toUpdate);
            }
            return true;
        }

        private void SaveFavoriteUpdate(Database database, DbFavorite favorite)
        {
            database.Cache.MarkFavoriteAsModified(favorite);
            database.SaveImmediatelyIfRequested();
            this.favoriteIcons.UpdateImageInDatabase(favorite, database);
            database.Cache.DetachFavorite(favorite);
        }

        private void ReportFavoriteUpdate(DbFavorite favorite, bool saved)
        {
            if (saved)
            {
                this.cache.Update(favorite);
                this.dispatcher.ReportFavoriteUpdated(favorite);
            }
            else
            {
                this.cache.Delete(favorite);
                this.dispatcher.ReportFavoriteDeleted(favorite);
            }
        }

        public void Delete(IFavorite favorite)
        {
            var favoritesToDelete = new List<IFavorite> { favorite };
            Delete(favoritesToDelete);
        }

        public void Delete(List<IFavorite> favorites)
        {
            try
            {
                this.TryDeleteInTransaction(favorites);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to delete favorites from database", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to delete favorites from database", exception);
            }
        }

        private void TryDeleteInTransaction(List<IFavorite> favorites)
        {
            using (var transaction = new TransactionScope())
            {
                this.TryDelete(favorites);
                transaction.Complete();
            }
            this.FinishRemove(favorites, favorites.Cast<DbFavorite>().ToList());
            this.groups.RefreshCache();
        }

        private void TryDelete(List<IFavorite> favorites)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                List<DbFavorite> favoritesToDelete = favorites.Cast<DbFavorite>().ToList();
                List<DbCredentialBase> redundantCredentialBase = SelectRedundantCredentialBase(favoritesToDelete);
                this.DeleteFavoritesFromDatabase(database, favoritesToDelete);
                database.SaveImmediatelyIfRequested();
                database.RemoveRedundantCredentialBase(redundantCredentialBase);
                database.SaveImmediatelyIfRequested();
 
            }
        }

        private static List<DbCredentialBase> SelectRedundantCredentialBase(IEnumerable<DbFavorite> favorites)
        {
            return favorites.Where(f => f.Details.CredentialBaseToRemove != null)
                            .Select(f => f.Details.CredentialBaseToRemove)
                            .ToList();
        }

        private void FinishRemove(List<IFavorite> favorites, List<DbFavorite> favoritesToDelete)
        {
            this.cache.Delete(favoritesToDelete);
            this.dispatcher.ReportFavoritesDeleted(favorites);
        }

        private void DeleteFavoritesFromDatabase(Database database, List<DbFavorite> favorites)
        {
            // we don't have to attach the details, because they will be deleted by reference constraints
            database.Cache.AttachAll(favorites);
            database.DeleteAll(favorites);
        }

        public SortableList<IFavorite> ToListOrderedByDefaultSorting()
        {
            return Data.Favorites.OrderByDefaultSorting(this);
        }

        public void ApplyCredentialsToAllFavorites(List<IFavorite> selectedFavorites, ICredentialSet credential)
        {
            try
            {
                this.TryApplyCredentials(selectedFavorites, credential);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to set credentials on favorites.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to set credentials on favorites.", exception);
            }
        }

        private void TryApplyCredentials(List<IFavorite> selectedFavorites, ICredentialSet credential)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                var dbFavorites = selectedFavorites.Cast<DbFavorite>().ToList();
                Data.Favorites.ApplyCredentialsToFavorites(selectedFavorites, credential);
                database.Cache.AttachAll(dbFavorites);
                // here we have to mark it modified, because caching detail properties
                // sets proper credential set reference
                database.Cache.MarkAsModified(dbFavorites);
                this.batchActions.SaveAndReportFavoritesUpdated(database, dbFavorites, selectedFavorites);
            }
        }

        public void SetPasswordToAllFavorites(List<IFavorite> selectedFavorites, string newPassword)
        {
            this.batchActions.SetPasswordToFavorites(selectedFavorites, newPassword);
        }

        public void ApplyDomainNameToAllFavorites(List<IFavorite> selectedFavorites, string newDomainName)
        {
            this.batchActions.ApplyDomainNameToFavorites(selectedFavorites, newDomainName);
        }

        public void ApplyUserNameToAllFavorites(List<IFavorite> selectedFavorites, string newUserName)
        {
            this.batchActions.ApplyUserNameToFavorites(selectedFavorites, newUserName);
        }

        public void UpdateFavoriteIcon(IFavorite favorite, string imageFilePath)
        {
            var toUpdate = favorite as DbFavorite;
            if (toUpdate == null)
                return;

            this.favoriteIcons.AssingNewIcon(toUpdate, imageFilePath);
        }

        public Image LoadFavoriteIcon(IFavorite favorite)
        {
            var toUpdate = favorite as DbFavorite;
            this.favoriteIcons.LoadImageFromDatabase(toUpdate);
            return toUpdate.ToolBarIconImage;
        }

        private void EnsureCache()
        {
            if (isLoaded)
                return;

            List<DbFavorite> loaded = LoadFromDatabase();
            this.cache.Add(loaded);
            this.isLoaded = true;
        }

        internal void RefreshCache()
        {
            List<DbFavorite> newlyLoaded = LoadFromDatabase();
            List<DbFavorite> oldFavorites = this.Cached;
            List<DbFavorite> missing = ListsHelper.GetMissingSourcesInTarget(newlyLoaded, oldFavorites, new ByIdComparer<DbFavorite>());
            List<DbFavorite> redundant = ListsHelper.GetMissingSourcesInTarget(oldFavorites, newlyLoaded, new ByIdComparer<DbFavorite>());
            List<DbFavorite> toUpdate = newlyLoaded.Where(favorite =>
            {
                DbFavorite previous = this.cache[favorite.Id];
                return previous != null && (previous.Version == null || favorite.Version == null ||
                    !previous.Version.SequenceEqual(favorite.Version));
            }).ToList();

            this.cache.Add(missing);
            this.cache.Delete(redundant);
            this.cache.Update(toUpdate);
            this.RefreshCachedItems();

            var missingToReport = missing.Cast<IFavorite>().ToList();
            var redundantToReport = redundant.Cast<IFavorite>().ToList();
            var updatedToReport = toUpdate.Cast<IFavorite>().ToList();

            this.dispatcher.ReportFavoritesAdded(missingToReport);
            this.dispatcher.ReportFavoritesDeleted(redundantToReport);
            this.dispatcher.ReportFavoritesUpdated(updatedToReport);
        }

        private void RefreshCachedItems()
        {
            foreach (DbFavorite favorite in this.cache)
            {
                favorite.ReleaseLoadedDetails();
            }
        }

        private List<DbFavorite> LoadFromDatabase()
        {
            try
            {
                return this.TryLoadFromDatabase();
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to load favorites from database.", exception);
            }
        }

        private List<DbFavorite> TryLoadFromDatabase()
        {
            // Retired ICA favorites are readable/editable but cannot be launched.
            string[] knownProtocols = this.connectionManager.GetReadableProtocols();
            using (Database database = DatabaseConnections.CreateInstance())
            {
                // to list because Linq to entities allows only cast to primitive types.
                // cant use connectionManager.IsKnownProtocol because it cant be translated to serverside query.
                List<DbFavorite> favorites = database.Favorites
                    .Where(f => knownProtocols.Contains(f.Protocol))
                    .ToList();
                database.Cache.DetachAll(favorites);
                favorites.ForEach(this.PrepareFavorite);
                return favorites;
            }
        }

        private void PrepareFavorite(DbFavorite favorite)
        {
            favorite.AssignStores(this.groups, this.credentials, this.dispatcher);
            // not real change, but synchronizing loaded properties to empty state, before details are loaded from DB.
            var correctOptions = this.connectionManager.UpdateProtocolPropertiesByProtocol(favorite.Protocol, new EmptyOptions());
            favorite.PrepareProtocolProperties(correctOptions);
        }

        #region IEnumerable members

        IEnumerator<IFavorite> IEnumerable<IFavorite>.GetEnumerator()
        {
            return GetEnumerator();
        }

        public IEnumerator<DbFavorite> GetEnumerator()
        {
            this.EnsureCache();
            return this.cache.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("Favorites:Cached={0}", this.cache.Count());
        }
    }
}
