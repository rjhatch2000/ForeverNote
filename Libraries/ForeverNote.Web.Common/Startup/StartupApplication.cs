using ForeverNote.Core;
using ForeverNote.Core.Caching;
using ForeverNote.Core.Data;
using ForeverNote.Core.Data.LiteDb;
using ForeverNote.Core.Data.Mongo;
using ForeverNote.Core.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Installation;
using LiteDB;
using MassTransit.JobService;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MongoDB.Driver;
using System.Resources;
using System;
using ForeverNote.Web.Common.Middleware;
using ForeverNote.Services;

namespace ForeverNote.Web.Common.Services
{
    public class StartupApplication : IStartupApplication
    {
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            //Data Layer
            RegisterDataLayer(services, configuration);

            // Cache
            RegisterCache(services);////, configuration);

            // Context
            RegisterContextService(services);

            // Configuration
            _ = services.AddScoped<ISettingService, SettingService>();

            ////// Authentication
            ////RegisterAuthentication(services, configuration);

            ////// Common
            ////services.AddScoped<IGenericAttributeService, GenericAttributeService>();
            ////services.AddScoped<ISearchTermService, SearchTermService>();

            // Installation
            _ = services.AddScoped<IInstallationService, InstallationService>();

            ////// Localization
            ////services.AddScoped<ILanguageService, LanguageService>();
            ////services.AddScoped<ITranslationService, TranslationService>();

            ////// Logging
            ////services.AddScoped<IActivityKeywordsProvider, ActivityKeywordsProvider>();
            ////services.AddScoped<ILogger, DefaultLogger>();

            ////// Marketing
            ////services.AddScoped<IPushNotificationsService, PushNotificationsService>();

            ////// Media
            //////TODO: Need more in Services/Media
            ////services.AddScoped<IDownloadService, DownloadService>();
            ////////services.AddScoped<IFileStore, RobotsTxtService>();
            ////services.AddScoped<IMimeMappingService, MimeMappingService>();
            ////services.AddScoped<IPictureService, PictureService>();

            ////// Messages
            ////services.AddScoped<IEmailSender, EmailSender>();
            ////services.AddScoped<IInteractiveFormService, InteractiveFormService>();
            ////services.AddScoped<IMessageTokenProvider, MessageTokenProvider>();
            ////services.AddScoped<IQueuedEmailService, QueuedEmailService>();
            ////services.AddScoped<ITokenizer, Tokenizer>();

            ////// Notebooks
            ////services.AddScoped<INotebookService, NotebookService>();

            ////// Notes
            ////services.AddScoped<INoteService, NoteService>();
            ////services.AddScoped<INoteTagService, NoteTagService>();

            ////// Security
            ////services.AddScoped<IEncryptionService, EncryptionService>();

            ////// Tasks
            ////services.AddScoped<IScheduleTaskService, ScheduleTaskService>();

            ////// Users
            ////////services.AddScoped<IUserActionEventService, UserActionEve>();
            ////services.AddScoped<IUserApiService, UserApiService>();
            ////services.AddScoped<IUserHistoryPasswordService, UserHistoryPasswordService>();
            ////services.AddScoped<IUserManagerService, UserManagerService>();
            ////services.AddScoped<IUserService, UserService>();

        }

        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {

        }

        private static void RegisterContextService(IServiceCollection serviceCollection)
        {
            //work context
            _ = serviceCollection.AddScoped<IWorkContext, WorkContext>();

            //////helper for Settings
            ////serviceCollection.AddScoped<IStoreHelper, StoreHelper>();
        }

        private static void RegisterDataLayer(IServiceCollection serviceCollection, IConfiguration configuration)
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
            {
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
                {
                    if (dbConfig.Singleton)
                        _ = serviceCollection.AddSingleton(_ => new LiteDatabase(dataProviderSettings.ConnectionString) { UtcDate = true });
                    else
                        _ = serviceCollection.AddScoped(_ => new LiteDatabase(dataProviderSettings.ConnectionString) { UtcDate = true });

                }
            }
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

        private static void RegisterCache(IServiceCollection serviceCollection)////, IConfiguration configuration)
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

        public int Priority => 0;
        public bool BeforeConfigure => false;


        private void RegisterFramework(IServiceCollection serviceCollection)
        {
            ////serviceCollection.AddScoped<IPageHeadBuilder, PageHeadBuilder>();

            ////serviceCollection.AddSingleton<IThemeList, ThemeList>();

            ////serviceCollection.AddScoped<IThemeProvider, ThemeProvider>();
            ////serviceCollection.AddScoped<IThemeContext, ThemeContext>();

            ////serviceCollection.AddScoped<SlugRouteTransformer>();

            ////serviceCollection.AddScoped<IResourceManager, ResourceManager>();

            ////if (DataSettingsManager.DatabaseIsInstalled())
            ////    serviceCollection.AddScoped<LocService>();
            ////else
            ////{
            ////    var provider = serviceCollection.BuildServiceProvider();
            ////    var tmp = provider.GetRequiredService<IStringLocalizerFactory>();
            ////    serviceCollection.AddScoped(_ => new LocService(tmp));
            ////}

            //powered by
            serviceCollection.AddSingleton<IPoweredByMiddlewareOptions, PoweredByMiddlewareOptions>();

            //////request reCAPTCHA service
            ////serviceCollection.AddHttpClient<GoogleReCaptchaValidator>();

            ////serviceCollection.AddScoped<IViewRenderService, ViewRenderService>();
        }
    }
}
