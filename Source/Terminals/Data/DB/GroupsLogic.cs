using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Core.Objects;
using System.Linq;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL persisted groups container
    /// </summary>
    internal class Groups : IGroups
    {
        private DataDispatcher dispatcher;

        private Favorites favorites;

        private readonly EntitiesCache<DbGroup> cache;

        private bool isLoaded;

        private List<DbGroup> Cached
        {
            get
            {
                this.CheckCache();
                return this.cache.ToList();
            }
        }

        /// <summary>
        /// Gets cached item by its database unique identifier
        /// </summary>
        internal DbGroup this[int id]
        {
            get
            {
                this.CheckCache();
                return this.cache.FirstOrDefault(candidate => candidate.Id == id);
            }
        }

        internal Groups()
        {
            this.cache = new EntitiesCache<DbGroup>();
        }

        public void AssignStores(DataDispatcher dispatcher, Favorites favorites)
        {
            this.dispatcher = dispatcher;
            this.favorites = favorites;
        }

        IGroup IGroups.this[string groupName]
        {
            get
            {
                this.CheckCache();
                return this.cache.FirstOrDefault(group => 
                    group.Name.Equals(groupName, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(IGroup group)
        {
            try
            {
                this.TryAdd(group);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to add group to database.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to add group to database.", exception);
            }
        }

        private void TryAdd(IGroup group)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                DbGroup toAdd = group as DbGroup;
                database.AddToGroups(toAdd);
                database.SaveImmediatelyIfRequested();
                database.Cache.DetachGoup(toAdd);
                this.cache.Add(toAdd);
                this.dispatcher.ReportGroupsAdded(new List<IGroup> {toAdd});
            }
        }

        public void Update(IGroup group)
        {
            try
            {
                this.TryUpdateGroup(group);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to update group in database", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to update group in database", exception);
            }

        }

        private void TryUpdateGroup(IGroup group)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                var toUpdate = group as DbGroup;
                database.Cache.Attach(toUpdate);
                this.TrySaveAndReport(toUpdate, database);
            }
        }

        private void TrySaveAndReport(DbGroup toUpdate, Database database)
        {
            try
            {
                this.SaveAndReportUpdated(database, toUpdate);
            }
            catch (DbUpdateConcurrencyException)
            {
                this.TryToRefreshUpdated(toUpdate, database);
            }
        }

        private void TryToRefreshUpdated(DbGroup toUpdate, Database database)
        {
            try
            {
                database.RefreshEntity(toUpdate);
            }
            catch (InvalidOperationException)
            {
                this.cache.Delete(toUpdate);
                this.dispatcher.ReportGroupsDeleted(new List<IGroup>(){ toUpdate });
                return;
            }
            this.SaveAndReportUpdated(database, toUpdate);
        }

        private void SaveAndReportUpdated(Database database, DbGroup toUpdate)
        {
            database.Cache.MarkAsModified(toUpdate);
            database.SaveImmediatelyIfRequested();
            database.Cache.Detach(toUpdate);
            this.cache.Update(toUpdate);
            this.dispatcher.ReportGroupsUpdated(new List<IGroup>() { toUpdate });
        }

        public void Delete(IGroup group)
        {
            try
            {
                this.TryDelete(group);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to remove group from database.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to remove group from database.", exception);
            }
        }

        private void TryDelete(IGroup group)
        {
            this.CheckCache();
            var toDelete = (DbGroup)group;
            List<IFavorite> changedFavorites = group.Favorites;
            List<DbGroup> children = this.CachedChilds(group);
            var originalParents = children.Select(child => child.Parent).ToList();
            try
            {
                using (Database database = DatabaseConnections.CreateInstance())
                using (var transaction = database.Database.BeginTransaction())
                {
                    foreach (DbGroup child in children)
                    {
                        child.Parent = null;
                        database.Cache.Attach(child);
                        database.Cache.MarkAsModified(child);
                        database.SaveImmediatelyIfRequested();
                        database.Cache.Detach(child);
                    }

                    database.Groups.Attach(toDelete);
                    database.Groups.Remove(toDelete);
                    database.SaveImmediatelyIfRequested();
                    transaction.Commit();
                }
            }
            catch
            {
                for (int index = 0; index < children.Count; index++)
                    children[index].Parent = originalParents[index];
                throw;
            }

            this.cache.Delete(toDelete);
            foreach (DbGroup child in children)
                this.dispatcher.ReportGroupsUpdated(new List<IGroup> { child });
            this.dispatcher.ReportGroupsDeleted(new List<IGroup> { group });
            this.dispatcher.ReportFavoritesUpdated(changedFavorites);
        }

        private List<DbGroup> CachedChilds(IGroup parent)
        {
            return this.cache.Where(candidate => parent.StoreIdEquals(candidate.Parent))
                .ToList();
        }

        public void Rebuild()
        {
            try
            {
                this.TryRebuild();
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to rebuild groups.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to rebuild groups.", exception);
            }
        }

        private void TryRebuild()
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                List<DbGroup> emptyGroups = this.DeleteEmptyGroupsFromDatabase(database);
                database.SaveImmediatelyIfRequested();
                List<IGroup> toReport = this.DeleteFromCache(emptyGroups);
                this.dispatcher.ReportGroupsDeleted(toReport);
            }
        }

        /// <summary>
        /// Call this method after the changes were committed into database, 
        /// to let the cache in last state as long as possible and ensure, that the commit didn't fail.
        /// </summary>
        private List<IGroup> DeleteFromCache(List<DbGroup> emptyGroups)
        {
            this.cache.Delete(emptyGroups);
            return emptyGroups.Cast<IGroup>().ToList();
        }

        /// <summary>
        /// Doesn't remove them from cache, only from database
        /// </summary>
        private List<DbGroup> DeleteEmptyGroupsFromDatabase(Database database)
        {
            List<DbGroup> emptyGroups = this.GetEmptyGroups();
            database.Cache.AttachAll(emptyGroups);
            database.DeleteAll(emptyGroups);
            return emptyGroups;
        }

        private List<DbGroup> GetEmptyGroups()
        {
            return this.cache.Where(group => ((IGroup)group).Favorites.Count == 0)
                .ToList();
        }

        internal void CacheCommittedGroups(List<IGroup> addedGroups)
        {
            this.CheckCache();
            this.cache.Add(addedGroups.Cast<DbGroup>().ToList());
            this.RefreshLoaded();
        }

        internal void RefreshCache()
        {
            List<DbGroup> newlyLoaded = this.Load(this.Cached);
            List<DbGroup> oldGroups = this.Cached;

            List<DbGroup> missing = ListsHelper.GetMissingSourcesInTarget(newlyLoaded, oldGroups);
            List<DbGroup> redundant = ListsHelper.GetMissingSourcesInTarget(oldGroups, newlyLoaded);
            this.cache.Add(missing);
            this.cache.Delete(redundant);
            this.RefreshLoaded();

            var missingToReport = missing.Cast<IGroup>().ToList();
            var redundantToReport = redundant.Cast<IGroup>().ToList();
            this.dispatcher.ReportGroupsRecreated(missingToReport, redundantToReport);
        }

        private void RefreshLoaded()
        {
            foreach (DbGroup group in this.cache)
            {
                group.ReleaseFavoriteIds();
            }
        }

        private void CheckCache()
        {
            if (isLoaded)
                return;

            List<DbGroup> loaded = LoadFromDatabase();
            this.AssignGroupsContainer(loaded);
            this.cache.Add(loaded);
            this.isLoaded = true;
        }

        private List<DbGroup> Load(List<DbGroup> toRefresh)
        {
            List<DbGroup> loaded = LoadFromDatabase(toRefresh);
            this.AssignGroupsContainer(loaded);
            return loaded;
        }

        private void AssignGroupsContainer(List<DbGroup> groups)
        {
            foreach (DbGroup group in groups)
            {
                group.AssignStores(this, this.dispatcher, this.favorites);
            }
        }

        private List<DbGroup> LoadFromDatabase()
        {
            try
            {
                return TryLoadFromDatabase();
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to load groups from database", exception);
            }
        }

        private static List<DbGroup> TryLoadFromDatabase()
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                List<DbGroup> groups = database.Groups.ToList();
                database.Cache.DetachAll(groups);
                return groups;
            }
        }

        private List<DbGroup> LoadFromDatabase(List<DbGroup> toRefresh)
        {
            try
            {
                return TryLoadFromDatabase(toRefresh);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to refresh groups from database", exception);
            }
        }

        private static List<DbGroup> TryLoadFromDatabase(List<DbGroup> toRefresh)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                if (toRefresh != null)
                    database.Cache.AttachAll(toRefresh);

                ((IObjectContextAdapter)database).ObjectContext.Refresh(RefreshMode.StoreWins, database.Groups);
                List<DbGroup> groups = database.Groups.Include("ParentGroup").ToList();
                database.Cache.DetachAll(groups);
                return groups;
            }
        }

        internal List<DbGroup> GetGroupsContainingFavorite(int favoriteId)
        {
            this.CheckCache();
            return this.cache.Where(candidate => candidate.ContainsFavorite(favoriteId))
                .ToList();
        }

        #region IEnumerable members

        public IEnumerator<IGroup> GetEnumerator()
        {
            this.CheckCache();
            return this.cache.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("Groups:Cached={0}", this.cache.Count());
        }
    }
}
