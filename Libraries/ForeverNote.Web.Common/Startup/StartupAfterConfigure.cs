using ForeverNote.Core.Caching;
using ForeverNote.Services.Alerts;
using ForeverNote.Core.Configuration;
using ForeverNote.Core.Data;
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
using ForeverNote.Services.Localization;
using ForeverNote.Services.Logging;
using ForeverNote.Services.Media;
using ForeverNote.Services.Migrations;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using ForeverNote.Services.Security;
using ForeverNote.Services.Tasks;
using ForeverNote.Services.Users;
using ForeverNote.Web.Common.Menu;
using ForeverNote.Web.Common.UI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
            ////////DataLayerRegistration.Register(services, configuration);

            ////////// Cache
            ////////RegisterCache(services, configuration);

            ////// Configuration
            ////services.AddScoped<ISettingService, SettingService>();

            RegisterInstallService(services);

            // Authentication
            RegisterAuthentication(services, configuration);

            // Common
            _ = services.AddScoped<IGenericAttributeService, GenericAttributeService>();

            // Installation

            // Localization
            _ = services.AddScoped<ILanguageService, LanguageService>();
            _ = services.AddScoped<ITranslationService, TranslationService>();

            // Logging
            _ = services.AddScoped<ILogger, DefaultLogger>();

            ////// Marketing
            ////services.AddScoped<IPushNotificationsService, PushNotificationsService>();

            // Media
            //TODO: Need more in Services/Media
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
            ////services.AddScoped<IMessageTokenProvider, MessageTokenProvider>();

            // Alerts
            _ = services.AddScoped<EmailSender>();
            _ = services.AddScoped<EmailTemplates>();
            _ = services.AddScoped<EmailQueue>();
            _ = services.AddScoped<QueuedEmailSender>();
            _ = services.AddScoped<NoteAlertService>();
            _ = services.AddScoped<ProjectService>();
            _ = services.AddScoped<HatService>();
            _ = services.AddScoped<RewardService>();
            _ = services.AddScoped<BingoService>();
            _ = services.AddScoped<TaskChangeService>();
            _ = services.AddScoped<TasksInAHatImportService>();

            // Notebooks
            _ = services.AddScoped<INotebookService, NotebookService>();
            _ = services.AddScoped<INotebookPictureService, NotebookPictureService>();

            // Notes
            _ = services.AddScoped<INoteService, NoteService>();
            _ = services.AddScoped<INoteImageService, NoteImageService>();
            _ = services.AddScoped<INoteRecordingService, NoteRecordingService>();
            _ = services.AddScoped<INoteFileService, NoteFileService>();
            _ = services.AddScoped<INoteExportService, NoteExportService>();
            _ = services.AddScoped<INoteImportService, NoteImportService>();
            _ = services.AddScoped<ITrashService, TrashService>();

            // Security
            _ = services.AddScoped<IApiKeyService, ApiKeyService>();
            _ = services.AddScoped<IEncryptionService, EncryptionService>();

            // Tasks
            _ = services.AddScoped<IScheduleTaskService, ScheduleTaskService>();
            _ = services.AddScoped<BackupFolders>();
            _ = services.AddScoped<ContentStore>();

            // Users
            ////services.AddScoped<IUserActionEventService, UserActionEve>();
            _ = services.AddScoped<IUserHistoryPasswordService, UserHistoryPasswordService>();
            _ = services.AddScoped<IUserManagerService, UserManagerService>();
            _ = services.AddScoped<IUserService, UserService>();
            _ = services.AddScoped<RoleService>();
            _ = services.AddScoped<CurrentAccount>();
            _ = services.AddScoped<AccessLog>();
            _ = services.AddScoped<UsageLimits>();
            _ = services.AddScoped<ForeverNote.Services.Reports.UsageReport>();
            _ = services.AddScoped<AccountRegistration>();
            _ = services.AddScoped<AccountDeletion>();
            _ = services.AddScoped<InactiveAccounts>();
            _ = services.AddScoped<PasswordResetLinks>();

        }

        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {

        }

        private void RegisterAuthentication(IServiceCollection serviceCollection, IConfiguration configuration)
        {
            _ = serviceCollection.AddScoped<IForeverNoteAuthenticationService, CookieAuthenticationService>();
            ////serviceCollection.AddScoped<ITwoFactorAuthenticationService, TwoFactorAuthenticationService>();
            ////serviceCollection.AddScoped<IExternalAuthenticationService, ExternalAuthenticationService>();
            ////serviceCollection.AddScoped<IRefreshTokenService, RefreshTokenService>();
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
                new UserSettings(),
                new CommonSettings(),
                new SecuritySettings(),
                new MediaSettings(),
                new StorageSettings(),
                new NoteAppSettings(),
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
