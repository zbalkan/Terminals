using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Linq;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL database implementation of managing credentials
    /// </summary>
    internal class StoredCredentials : ICredentials
    {
        private readonly DataDispatcher dispatcher;

        public event EventHandler CredentialsChanged;

        private readonly EntitiesCache<DbCredentialSet> cache = new EntitiesCache<DbCredentialSet>();

        private bool isLoaded;

        public StoredCredentials(DataDispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        ICredentialSet ICredentials.this[Guid id]
        {
            get
            {
                return this[id];
            }
        }

        internal DbCredentialSet this[Guid id]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Guid == id);
            }
        }

        internal DbCredentialSet this[int storeId]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Id == storeId);
            }
        }

        ICredentialSet ICredentials.this[string name]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Name
                   .Equals(name, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(ICredentialSet toAdd)
        {
            try // no concurrency here, because there are no dependences on other tables
            {
                this.TryAdd(toAdd);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to add credential to database", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to add credential to database", exception);
            }
        }

        private void TryAdd(ICredentialSet toAdd)
        {
            var credentialToAdd = toAdd as DbCredentialSet;
            AddToDatabase(credentialToAdd);
            this.cache.Add(credentialToAdd);
        }

        private static void AddToDatabase(DbCredentialSet credentialToAdd)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                database.CredentialBase.Add(credentialToAdd);
                database.SaveImmediatelyIfRequested();
                database.Cache.Detach(credentialToAdd);
            }
        }

        public void Remove(ICredentialSet toRemove)
        {
            try
            {
                this.TryRemove(toRemove);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to remove credential from database.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to remove credential from database.", exception);
            }
        }

        private void TryRemove(ICredentialSet toRemove)
        {
            var credentailToRemove = toRemove as DbCredentialSet;
            DeleteFromDatabase(credentailToRemove);
            this.cache.Delete(credentailToRemove);
        }

        private static void DeleteFromDatabase(DbCredentialSet credentailToRemove)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                database.CredentialBase.Attach(credentailToRemove);
                database.CredentialBase.Remove(credentailToRemove);
                database.SaveImmediatelyIfRequested();
            }
        }

        public void Update(ICredentialSet toUpdate)
        {
            try
            {
                this.TryUpdate(toUpdate);
            }
            catch (DbUpdateException exception)
            {
                throw new PersistenceOperationException("Unable to update credential set.", exception);
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to update credential set.", exception);
            }
        }

        private void TryUpdate(ICredentialSet toUpdate)
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                var credentialToUpdate = toUpdate as DbCredentialSet;
                database.CredentialBase.Attach(credentialToUpdate);
                database.Cache.MarkAsModified(credentialToUpdate);
                database.SaveImmediatelyIfRequested();
                database.Cache.Detach(credentialToUpdate);
                this.cache.Update(credentialToUpdate);
            }
        }

        public void UpdatePasswordsByNewKeyMaterial(string newKeyMaterial)
        {
            this.RefreshCache();
        }

        private void EnsureCache()
        {
            if (this.isLoaded)
                return;

            this.ReloadCache();
            this.isLoaded = true;
        }

        internal void RefreshCache()
        {
            List<DbCredentialSet> loaded = LoadFromDatabase();
            this.cache.Clear();
            this.cache.Add(loaded);
            if (CredentialsChanged != null)
                CredentialsChanged(this, new EventArgs());
        }

        private void ReloadCache()
        {
            List<DbCredentialSet> loaded = LoadFromDatabase();
            this.cache.Add(loaded);
        }

        private List<DbCredentialSet> LoadFromDatabase()
        {
            try
            {
                return TryLoadFromDatabase();
            }
            catch (EntityException exception)
            {
                throw new PersistenceOperationException("Unable to load credentials from database.", exception);
            }
        }

        private static List<DbCredentialSet> TryLoadFromDatabase()
        {
            using (Database database = DatabaseConnections.CreateInstance())
            {
                return database.CredentialBase.OfType<DbCredentialSet>().ToList();
            }
        }

        #region IEnumerable members

        public IEnumerator<ICredentialSet> GetEnumerator()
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
            return string.Format("StoredCredentials:Cached={0}", this.cache.Count());
        }
    }
}
