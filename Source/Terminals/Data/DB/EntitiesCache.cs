using System.Collections;
using System.Collections.Generic;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Represents caching of entities based on their integer unique identifier
    /// </summary>
    internal class EntitiesCache<TEntity> : IEnumerable<TEntity>
        where TEntity : class, IIntegerKeyEnityty
    {
        private readonly Dictionary<int, TEntity> cache = new Dictionary<int, TEntity>();

        internal bool IsEmpty
        {
            get { return this.cache.Count == 0; }
        }

        internal TEntity this[int id]
        {
            get
            {
                TEntity value;
                this.cache.TryGetValue(id, out value);
                return value;
            }
        }

        internal bool Add(TEntity toAdd)
        {
            if (toAdd == null || this.cache.ContainsKey(toAdd.Id))
                return false;

            this.cache.Add(toAdd.Id, toAdd);
            return true;
        }

        internal void Add(List<TEntity> toAdd)
        {
            foreach (TEntity item in toAdd)
                this.Add(item);
        }

        internal bool Delete(TEntity toDelete)
        {
            return toDelete != null && this.cache.Remove(toDelete.Id);
        }

        internal void Delete(List<TEntity> toDelete)
        {
            foreach (TEntity item in toDelete)
                this.Delete(item);
        }

        internal void Clear()
        {
            this.cache.Clear();
        }

        internal void Update(List<TEntity> toUpdate)
        {
            foreach (TEntity item in toUpdate)
            {
                this.Update(item);
            }
        }

        internal void Update(TEntity item)
        {
            this.cache[item.Id] = item;
        }

        #region IEnumerable members

        public IEnumerator<TEntity> GetEnumerator()
        {
            return this.cache.Values.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return this.GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("EntitiesCache:Count={0}", this.cache.Count);
        }
    }
}
