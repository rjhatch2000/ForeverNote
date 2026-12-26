using ForeverNote.Core.Caching;
using ForeverNote.Core.Configuration;
using ForeverNote.Core.Data;
using ForeverNote.Core.Data.LiteDb;
using ForeverNote.Core.Data.Mongo;
using ForeverNote.Core.Domain.Catalog;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Security;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Extensions;
using ForeverNote.Core.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Core.Infrastructure.Migrations;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Common;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Installation;
using ForeverNote.Services.Localization;
using ForeverNote.Services.Logging;
using ForeverNote.Services.Media;
using ForeverNote.Services.Messages;
using ForeverNote.Services.Migrations;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Security;
using ForeverNote.Services.Tasks;
using ForeverNote.Services.Users;
using ForeverNote.Web.Common.Menu;
using ForeverNote.Web.Common.UI;
using LiteDB;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using System;
using System.Collections.Generic;

namespace ForeverNote.Web.Common.Startup
{
    public class StartupAfterConfigure : IStartupApplication
    {
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            _ = services.AddScoped<IForeverNoteHtmlHelper, ForeverNoteHtmlHelper>();

            //services.AddScoped(UserSettings, UserSettings);
            RegisterSettings(services);
            ////services.AddSettings();
            //////////Data Layer
            ////////RegisterDataLayer(services, configuration);

            ////////// Cache
            ////////RegisterCache(services, configuration);

            ////// Configuration
            ////services.AddScoped<ISettingService, SettingService>();

            RegisterInstallService(services);

            // Authentication
            RegisterAuthentication(services, configuration);

            // Common
            _ = services.AddScoped<IGenericAttributeService, GenericAttributeService>();
            _ = services.AddScoped<ISearchTermService, SearchTermService>();

            // Installation
            _ = services.AddScoped<IInstallationService, InstallationService>();

            // Localization
            _ = services.AddScoped<ILanguageService, LanguageService>();
            _ = services.AddScoped<ITranslationService, TranslationService>();

            // Logging
            _ = services.AddScoped<IActivityKeywordsProvider, ActivityKeywordsProvider>();
            _ = services.AddScoped<ILogger, DefaultLogger>();

            ////// Marketing
            ////services.AddScoped<IPushNotificationsService, PushNotificationsService>();

            // Media
            //TODO: Need more in Services/Media
            _ = services.AddScoped<IDownloadService, DownloadService>();
            ////services.AddScoped<IMimeMappingService, MimeMappingService>();
            _ = services.AddScoped<IPictureService, PictureService>();

            _ = services.AddScoped<IMediaFileStore>(serviceProvider =>
            {
                var fileStore = new FileSystemStore(CommonPath.WebRootPath);
                return new DefaultMediaFileStore(fileStore);
            });
            _ = services.AddScoped<IXmlSiteMap, XmlSiteMap>();


            // Messages
            ////services.AddScoped<IEmailSender, EmailSender>();
            _ = services.AddScoped<IInteractiveFormService, InteractiveFormService>();
            ////services.AddScoped<IMessageTokenProvider, MessageTokenProvider>();
            _ = services.AddScoped<IQueuedEmailService, QueuedEmailService>();
            _ = services.AddScoped<ITokenizer, Tokenizer>();

            // Notebooks
            _ = services.AddScoped<INotebookService, NotebookService>();

            // Notes
            _ = services.AddScoped<INoteService, NoteService>();
            _ = services.AddScoped<INoteTagService, NoteTagService>();
            _ = services.AddScoped<ITrashService, TrashService>();

            // Security
            _ = services.AddScoped<IEncryptionService, EncryptionService>();

            // Tasks
            _ = services.AddScoped<IScheduleTaskService, ScheduleTaskService>();

            // Users
            ////services.AddScoped<IUserActionEventService, UserActionEve>();
            _ = services.AddScoped<IUserApiService, UserApiService>();
            _ = services.AddScoped<IUserHistoryPasswordService, UserHistoryPasswordService>();
            _ = services.AddScoped<IUserManagerService, UserManagerService>();
            _ = services.AddScoped<IUserService, UserService>();

        }

        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {

        }

        private void RegisterAuthentication(IServiceCollection serviceCollection, IConfiguration configuration)
        {
            _ = serviceCollection.AddScoped<IForeverNoteAuthenticationService, CookieAuthenticationService>();
            _ = serviceCollection.AddScoped<IApiAuthenticationService, ApiAuthenticationService>();
            ////serviceCollection.AddScoped<IJwtBearerAuthenticationService, JwtBearerAuthenticationService>();
            ////serviceCollection.AddScoped<ITwoFactorAuthenticationService, TwoFactorAuthenticationService>();
            ////serviceCollection.AddScoped<IExternalAuthenticationService, ExternalAuthenticationService>();
            ////serviceCollection.AddScoped<IJwtBearerCustomerAuthenticationService, JwtBearerCustomerAuthenticationService>();
            ////serviceCollection.AddScoped<IRefreshTokenService, RefreshTokenService>();
        }

        private void RegisterDataLayer(IServiceCollection serviceCollection, IConfiguration configuration)
        {
            var dbConfig = new DatabaseConfig();
            configuration.GetSection("Database").Bind(dbConfig);

            var applicationInsights = new ApplicationInsightsConfig();
            configuration.GetSection("ApplicationInsights").Bind(applicationInsights);

            var dataProviderSettings = DataSettingsManager.LoadSettings();
            if (string.IsNullOrEmpty(dataProviderSettings.ConnectionString))
            {
                _ = serviceCollection.AddTransient(_ => dataProviderSettings);

                if (dbConfig.UseLiteDb)
                    _ = serviceCollection.AddSingleton(_ => new LiteDatabase(dbConfig.LiteDbConnectionString));
            }
            if (dataProviderSettings.IsValid())
                if (dataProviderSettings.DbProvider != DbProvider.LiteDB)
                {
                    var connectionString = dataProviderSettings.ConnectionString;
                    var mongoUrl = new MongoUrl(connectionString);
                    var databaseName = mongoUrl.DatabaseName;
                    var clientSettings = MongoClientSettings.FromConnectionString(connectionString);

                    ////if (applicationInsights.Enabled)
                    ////    clientSettings.ClusterConfigurator = builder => { builder.Subscribe(new ApplicationInsightsSubscriber(serviceCollection)); };

                    _ = serviceCollection.AddScoped(_ => new MongoClient(clientSettings).GetDatabase(databaseName));

                }
                else
                    if (dbConfig.Singleton)
                    _ = serviceCollection.AddSingleton(_ => new LiteDatabase(dataProviderSettings.ConnectionString) { UtcDate = true });
                else
                    _ = serviceCollection.AddScoped(_ => new LiteDatabase(dataProviderSettings.ConnectionString) { UtcDate = true });
            if (!dbConfig.UseLiteDb)
            {
                //database context
                _ = serviceCollection.AddScoped<IDatabaseContext, MongoDBContext>();
                //store files context - grid fs
                _ = serviceCollection.AddScoped<IStoreFilesContext, MongoStoreFilesContext>();
                //Mongo Repository
                _ = serviceCollection.AddScoped(typeof(IRepository<>), typeof(MongoRepository<>));
            }
            else
            {
                //database context
                _ = serviceCollection.AddScoped<IDatabaseContext, LiteDBContext>();
                //store files context - grid fs
                _ = serviceCollection.AddScoped<IStoreFilesContext, LiteDBStoreFilesContext>();
                //Mongo Repository
                _ = serviceCollection.AddScoped(typeof(IRepository<>), typeof(LiteDBRepository<>));
            }
        }

        private void RegisterCache(IServiceCollection serviceCollection, IConfiguration configuration)
        {
            ////var config = new RedisConfig();
            ////configuration.GetSection("Redis").Bind(config);

            _ = serviceCollection.AddSingleton<ICacheBase, MemoryCacheBase>();

            ////if (config.RedisPubSubEnabled)
            ////{
            ////    var redis = ConnectionMultiplexer.Connect(config.RedisPubSubConnectionString);
            ////    serviceCollection.AddSingleton(_ => redis.GetSubscriber());
            ////    serviceCollection.AddSingleton<IMessageBus, RedisMessageBus>();
            ////    serviceCollection.AddSingleton<ICacheBase, RedisMessageCacheManager>();
            ////    return;
            ////}
            ////var rabbit = new RabbitConfig();
            ////configuration.GetSection("Rabbit").Bind(rabbit);
            ////if (rabbit.RabbitCachePubSubEnabled && rabbit.RabbitEnabled)
            ////{
            ////    serviceCollection.AddSingleton<ICacheBase, RabbitMqMessageCacheManager>();
            ////}
        }

        private void RegisterInstallService(IServiceCollection serviceCollection)
        {
            var databaseInstalled = DataSettingsManager.DatabaseIsInstalled();
            if (!databaseInstalled)
            {
                //installation service
                ////_ = serviceCollection.AddScoped<IInstallationLocalizedService, InstallationLocalizedService>();
                _ = serviceCollection.AddScoped<IInstallationService, InstallationService>();
            }

            _ = serviceCollection.AddScoped<IMigrationProcess, MigrationProcess>();
        }

        //TODO: Make sure this is more dynamic, AKA using the .AddSettings() extension
        private void RegisterSettings(IServiceCollection serviceCollection)
        {
            ////public static void AddSettings(this IServiceCollection services)
            ////{
            ////var typeSearcher = new TypeSearcher();
            var settings = new List<ISettings>
            {
                (ISettings)Activator.CreateInstance(typeof(UserSettings)),
                (ISettings)Activator.CreateInstance(typeof(CommonSettings)),
                (ISettings)Activator.CreateInstance(typeof(SecuritySettings)),
                (ISettings)Activator.CreateInstance(typeof(MessageTemplatesSettings)),
                (ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                (ISettings)Activator.CreateInstance(typeof(MediaSettings)),
                (ISettings)Activator.CreateInstance(typeof(StorageSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
                ////(ISettings)Activator.CreateInstance(typeof(CatalogSettings)),
            };// typeSearcher.ClassesOfType<ISettings>();

            //var instances = settings.Select(x => (ISettings)Activator.CreateInstance(x));
            foreach (var item in settings)
            {
                _ = serviceCollection.AddScoped(item!.GetType(), (x) =>
                {
                    var type = item.GetType();
                    ////var storeId = "";
                    var settingService = x.GetRequiredService<ISettingService>();
                    ////var store = x.GetRequiredService<IStoreHelper>().StoreHost;
                    ////if (store != null)
                    ////    storeId = store.Id;

                    ////return settingService.LoadSetting(type, storeId);
                    return settingService.LoadSetting(type);
                });
            }
            ////}

        }

        public int Priority => 100;
        public bool BeforeConfigure => false;
    }
}
