using ForeverNote.Core.Data;
using ForeverNote.Core.Infrastructure.Migrations;
using ForeverNote.Services.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Migrations
{
    public class MigrationProcess : IMigrationProcess
    {
        private readonly IDatabaseContext _databaseContext;
        private readonly ILogger _logger;
        private readonly IRepository<MigrationDb> _migrationRepository;
        private readonly IServiceProvider _serviceProvider;

        public MigrationProcess(
            IDatabaseContext databaseContext,
            ILogger logger,
            IRepository<MigrationDb> migrationRepository,
            IServiceProvider serviceProvider
        )
        {
            _databaseContext = databaseContext;
            _logger = logger;
            _migrationRepository = migrationRepository;
            _serviceProvider = serviceProvider;
        }

        public virtual MigrationResult RunProcess(IMigration migration)
        {
            var result = RunProcessInternal(migration);
            try
            {
                if (result.Success)
                    SaveMigration(result);
                else
                    _ = _logger.Error($"Something went wrong during migration process {migration.Name}");
                return result;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Exception run migration {migration.Name}", ex);
            }
        }

        private MigrationResult RunProcessInternal(IMigration migration)
        {
            var model = new MigrationResult
            {
                Success = migration.UpgradeProcess(_databaseContext, _serviceProvider),
                Migration = migration,
            };
            return model;
        }

        private void SaveMigration(MigrationResult migrationResult, bool install = false)
        {
            _ = _migrationRepository.Insert(new MigrationDb()
            {
                Identity = migrationResult.Migration.Identity,
                Name = migrationResult.Migration.Name,
                Version = migrationResult.Migration.Version.ToString(),
                CreatedOnUtc = DateTime.UtcNow,
                InstallApp = install
            });
        }

        private IList<MigrationDb> GetMigrationDb()
        {
            return _migrationRepository.Table.ToList();
        }

        public virtual void RunMigrationProcess()
        {
            var migrationsDb = GetMigrationDb();
            var migrationManager = new MigrationManager();
            foreach (var item in migrationManager.GetCurrentMigrations())
            {
                if (migrationsDb.FirstOrDefault(x => x.Identity == item.Identity) == null)
                {
                    _ = RunProcess(item);
                }
            }
        }

        public virtual void InstallApplication()
        {
            var migrationManager = new MigrationManager();
            foreach (var item in migrationManager.GetCurrentMigrations())
            {
                SaveMigration(new MigrationResult()
                {
                    Migration = item,
                    Success = true
                }, true);
            }
        }
    }
}
