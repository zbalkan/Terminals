using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.Forms.Controls
{
    internal partial class FavoritesSearchBox : UserControl
    {
        /// <summary>
        /// Informs, that user requests new search by changing the text to search or press enter key,
        /// or click on search button. Event is delayed by 250 ms, but fired in GUI thread.
        /// If user doesnt cancel, returns found favorites.
        /// </summary>
        public event EventHandler<FavoritesFoundEventArgs> Found;

        /// <summary>
        /// User requests to cancel currently running search by click on cancel button or by press of Escape key.
        /// </summary>
        public event EventHandler Canceled;

        private bool alreadySearched;

        private IPersistence persistence;

        private readonly Settings settings = Settings.Instance;

        public FavoritesSearchBox()
        {
            InitializeComponent();
        }

        internal void LoadEvents(IPersistence persistence)
        {
            this.persistence = persistence;
            this.searchTextBox.SearchedTexts = settings.SavedSearches;
            this.persistence.Dispatcher.FavoritesChanged += new FavoritesChangedEventHandler(PersistenceFavoritesChanged);
        }

        internal void UnloadEvents()
        {
            settings.SavedSearches = this.searchTextBox.SearchedTexts;
            // if the panel is not visible, the loading never happens, and the persistence
            // doesnt have to be assigned
            if (this.persistence != null)
                this.persistence.Dispatcher.FavoritesChanged -= new FavoritesChangedEventHandler(PersistenceFavoritesChanged);
        }

        /// <summary>
        /// we dont want to change the search user control state,
        /// we only want to kick off new search of favorites.
        /// Using this as an persistence event handler allowes to keep the results list up to date with the cache
        /// </summary>
        private void PersistenceFavoritesChanged(FavoritesChangedEventArgs args)
        {
            if (this.alreadySearched)
                this.RefreshSearch();
            else
                this.FireCanceled();
        }

        private void RefreshSearch()
        {
            string searchText = this.searchTextBox.SearchText;
            if (string.IsNullOrEmpty(searchText))
                this.SearchTextBoxCancel(this, EventArgs.Empty);
            else
                this.StartSearch(searchText);
        }

        private void SearchTextBoxStart(object sender, SearchEventArgs e)
        {
            this.alreadySearched = true;
            this.StartSearch(e.SearchText);
        }

        private void StartSearch(string searchText)
        {
            var criteria = new FavoritesSearch(this.persistence.Favorites, searchText);
            this.FireFound(criteria.Find());
        }

        private void SearchTextBoxCancel(object sender, EventArgs e)
        {
            this.alreadySearched = false;
            this.FireCanceled();
        }

        private void FireCanceled()
        {
            if (this.Canceled != null)
                this.Canceled(this, EventArgs.Empty);
        }

        private void FireFound(List<IFavorite> found)
        {
            if (this.Found != null)
                this.Found(this, new FavoritesFoundEventArgs(found));
        }
    }
}
