using ForeverNote.Core.Data;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Core.Infrastructure.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace ForeverNote.Web.Common.Infrastructure
{
    public static class DatabaseExtensions
    {
        /// <summary>
        /// Bring the database up to date: first the schema, then the data migrations (e.g. the default user)
        /// </summary>
        public static void UpdateForeverNoteDatabase(this IServiceProvider services)
        {
            if (!DataSettingsManager.DatabaseIsInstalled())
                return;

            using var scope = services.CreateScope();
            var provider = scope.ServiceProvider;
            if (provider.GetRequiredService<AppConfig>().SkipMigrationProcess)
                return;

            provider.GetRequiredService<IDatabaseContext>().UpdateSchema();
            provider.GetRequiredService<IMigrationProcess>().RunMigrationProcess();
        }
    }
}
