using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terminals.Data;

namespace Terminals.Forms.Controls
{
    /// <summary>
    /// Comparison of favorite to match search text
    /// </summary>
    internal class FavoritesSearch
    {
        private readonly CompareInfo invariantCompare = CultureInfo.InvariantCulture.CompareInfo;

        private readonly string[] criteria;

        private readonly IFavorites favoritesSource;

        public FavoritesSearch(IFavorites favoritesSource, string searchText)
        {
            this.favoritesSource = favoritesSource;
            this.criteria = this.ParseSearchText(searchText);
        }

        private string[] ParseSearchText(string searchText)
        {
            string[] words = searchText.Split(' ');
            return words.Where(word => !String.IsNullOrEmpty(word)).ToArray();
        }

        internal List<IFavorite> Find()
        {
            // already sorted, we dont have to sort the results once again
            SortableList<IFavorite> all = this.favoritesSource.ToListOrderedByDefaultSorting();
            return all.Where(Meet).ToList();
        }

        private bool Meet(IFavorite favorite)
        {
            if (this.Contains(favorite.Protocol))
                return true;

            if (this.Contains(favorite.Name))
                return true;

            if (this.Contains(favorite.ServerName))
                return true;

            if (this.Contains(favorite.Port.ToString(CultureInfo.InvariantCulture)))
                return true;

            return this.Contains(favorite.Notes);
        }

        private bool Contains(string word)
        {
            if (string.IsNullOrEmpty(word))
                return false;

            // this is recomended way how to do invariant culture string.Contains ignore case comparison.
            return this.criteria.Any(part => this.invariantCompare.IndexOf(word, part, CompareOptions.IgnoreCase) >= 0);
        }
    }
}