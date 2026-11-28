using System;
using System.Collections.Generic;
using System.Text;
using Terminals.Data;
using Terminals.Integration.Import.RdcMan;

namespace Terminals.Integration.Import
{
    internal class Importers : Integration<IImport>
    {
        private readonly IPersistence persistence;

        public Importers(IPersistence persistence)
        {
            this.persistence = persistence;
        }

        internal string GetProvidersDialogFilter()
        {
            LoadProviders();

            StringBuilder stringBuilder = new StringBuilder();
            // work with copy because it is modified
            Dictionary<string, IImport> extraImporters = new Dictionary<string, IImport>(providers);
            AddTerminalsImporter(extraImporters, stringBuilder);

            foreach (KeyValuePair<string, IImport> importer in extraImporters)
            {
                AddProviderFilter(stringBuilder, importer.Value);
            }

            return stringBuilder.ToString();
        }

        /// <summary>
        /// Forces terminals importer to be on first place
        /// </summary>
        private void AddTerminalsImporter(Dictionary<string, IImport> extraImporters, StringBuilder stringBuilder)
        {
            if (extraImporters.ContainsKey(ImportTerminals.TERMINALS_FILEEXTENSION))
            {
                IImport terminalsImporter = extraImporters[ImportTerminals.TERMINALS_FILEEXTENSION];
                AddProviderFilter(stringBuilder, terminalsImporter);
                extraImporters.Remove(ImportTerminals.TERMINALS_FILEEXTENSION); 
            }
        }

        /// <summary>
        /// Loads a new collection of favorites from source file.
        /// The newly created favorites aren't imported into configuration.
        /// </summary>
        internal List<FavoriteConfigurationElement> ImportFavorites(String Filename)
        {
            IImport importer = FindProvider(Filename);

            if (importer == null)
                return new List<FavoriteConfigurationElement>();

            return importer.ImportFavorites(Filename);
        }

        internal List<FavoriteConfigurationElement> ImportFavorites(String[] files)
        {
            var favorites =  new List<FavoriteConfigurationElement>();
            foreach (string file in files)
            {
                favorites.AddRange(ImportFavorites(file));
            }
            return favorites;
        }

        protected override void LoadProviders()
        {
            if (providers == null)
            {
                providers = new Dictionary<string, IImport>();
                providers.Add(ImportTerminals.TERMINALS_FILEEXTENSION, new ImportTerminals(this.persistence));
                providers.Add(ImportRDP.FILE_EXTENSION, new ImportRDP());
                providers.Add(ImportvRD.FILE_EXTENSION, new ImportvRD(this.persistence));
                providers.Add(ImportMuRD.FILE_EXTENSION, new ImportMuRD());
                providers.Add(ImportRdcMan.FILE_EXTENSION, new ImportRdcMan(this.persistence));
            }
        }
    }
}
