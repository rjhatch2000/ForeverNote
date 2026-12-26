using ForeverNote.Core.Data;
using ForeverNote.Core.Data.LiteDb;
using ForeverNote.Core.Data.Mongo;
using ForeverNote.Core.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
//using ForeverNote.Services.Authentication;
using ForeverNote.Web.Common.Infrastructure;
using LiteDB;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace ForeverNote.Web.Common.Startup
{
    public class StartupBeforeConfigure : IStartupApplication
    {
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            services.AddSettings();
            //////////Data Layer
            ////////RegisterDataLayer(services, configuration);

            ////////// Cache
            ////////RegisterCache(services, configuration);

            ////// Configuration
            ////services.AddScoped<ISettingService, SettingService>();

            // Authentication
            ////RegisterAuthentication(services, configuration);

            ////// Common
            ////services.AddScoped<IGenericAttributeService, GenericAttributeService>();
            ////services.AddScoped<ISearchTermService, SearchTermService>();

            ////// Installation
            ////services.AddScoped<IInstallationService, InstallationService>();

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

            services.AddForeverNoteAuthentication(configuration);
        }

        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {

        }

        public int Priority => 100;
        public bool BeforeConfigure => true;
    }
}
