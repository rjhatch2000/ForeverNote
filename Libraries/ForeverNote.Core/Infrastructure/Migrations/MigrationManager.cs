using ForeverNote.Core.Infrastructure.TypeSearch;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Core.Infrastructure.Migrations
{
    public class MigrationManager
    {
        private readonly IEnumerable<Type> _migrationConfigurations;

        public MigrationManager()
        {
            var typeSearcher = new TypeSearcher();
            _migrationConfigurations = typeSearcher.ClassesOfType<IMigration>();
        }

        /// <summary>
        /// Get all migrations
        /// </summary>
        /// <returns></returns>
        public IEnumerable<IMigration> GetAllMigrations()
        {
            return _migrationConfigurations
                //.Where(PluginExtensions.OnlyInstalledPlugins) //TODO: add plugin support and enable?
                .Select(mg => (IMigration)Activator.CreateInstance(mg))
                .OrderBy(mg => mg!.Priority);
        }

        /// <summary>
        /// Get current migrations 
        /// </summary>
        /// <returns></returns>
        public IEnumerable<IMigration> GetCurrentMigrations()
        {
            var currentDbVersion = new DbVersion(int.Parse(ForeverNoteVersion.MajorVersion), int.Parse(ForeverNoteVersion.MinorVersion));

            return GetAllMigrations()
                .Where(x => currentDbVersion.CompareTo(x.Version) >= 0)
                .OrderBy(mg => mg.Version.ToString())
                .ThenBy(mg => mg.Priority)
                .ToList();
        }
    }
}
