using ForeverNote.Core.Data;
using ForeverNote.Core.Data.LiteDb;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Web.Common.Infrastructure;
using LiteDB;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ForeverNote.Web.Common.Startup
{
    internal static class DataLayerRegistration
    {
        public static void Register(IServiceCollection serviceCollection, IConfiguration configuration)
        {
            _ = serviceCollection.AddScoped<ICurrentUser, WebCurrentUser>();

            var dbConfig = new DatabaseConfig();
            configuration.GetSection("Database").Bind(dbConfig);

            var settings = DataSettingsManager.LoadSettings();
            if (!settings.IsValid())
                _ = serviceCollection.AddTransient(_ => settings);

            if (dbConfig.UseLiteDb || settings.DbProvider == DbProvider.LiteDB)
            {
                RegisterLiteDb(serviceCollection, dbConfig, settings);
                return;
            }

            _ = serviceCollection.AddDbContext<ForeverNoteDbContext>(options => options.UseNpgsql(settings.ConnectionString));
            _ = serviceCollection.AddScoped<OwnedIds>();
            _ = serviceCollection.AddScoped<IDatabaseContext, PostgresDatabaseContext>();
            _ = serviceCollection.AddScoped<IStoreFilesContext, PostgresStoreFilesContext>();
            _ = serviceCollection.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        }

        private static void RegisterLiteDb(IServiceCollection serviceCollection, DatabaseConfig dbConfig, DataSettings settings)
        {
            if (!settings.IsValid())
                _ = serviceCollection.AddSingleton(_ => new LiteDatabase(dbConfig.LiteDbConnectionString));
            else if (dbConfig.Singleton)
                _ = serviceCollection.AddSingleton(_ => new LiteDatabase(settings.ConnectionString) { UtcDate = true });
            else
                _ = serviceCollection.AddScoped(_ => new LiteDatabase(settings.ConnectionString) { UtcDate = true });

            _ = serviceCollection.AddScoped<IDatabaseContext, LiteDBContext>();
            _ = serviceCollection.AddScoped<IStoreFilesContext, LiteDBStoreFilesContext>();
            _ = serviceCollection.AddScoped(typeof(IRepository<>), typeof(LiteDBRepository<>));
        }
    }
}
