using ForeverNote.API.Factories.Notebooks;
using ForeverNote.API.Infrastructure.ApiKeys;
using ForeverNote.API.Infrastructure.Owners;
using ForeverNote.Core.Domain;
using ForeverNote.MVC.Areas.Install;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Tasks;
using ForeverNote.Web.Common.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using StartupBase = ForeverNote.Core.Infrastructure.StartupBase;

//asks for the database and the first account when the app has none yet
if (!await InstallApp.Run(args))
    return;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options => options.Filters.Add<WakeTasksFilter>());

//BEGIN GN
//add configuration
builder.Host.UseDefaultServiceProvider((_, options) =>
{
    options.ValidateScopes = false;
    options.ValidateOnBuild = false;
});

builder.Services.AddMemoryCache(); //TODO: Added to get this to work (?)

var config = builder.Configuration;
_ = config.SetBasePath(builder.Environment.ContentRootPath);
_ = config.AddJsonFile("App_Data/appsettings.json", optional: true, reloadOnChange: true);
_ = config.AddEnvironmentVariables();
if (args != null)
{
    _ = config.AddCommandLine(args);
    var appsettings = config["appsettings"];
    var param = config["Directory"];
    if (!string.IsNullOrEmpty(appsettings) && !string.IsNullOrEmpty(param))
        _ = config.AddJsonFile($"App_Data/{param}/appsettings.json", optional: false, reloadOnChange: true);
}

//////create logger
////Log.Logger = new LoggerConfiguration().ReadFrom.Configuration(builder.Configuration).CreateLogger();

//add services
StartupBase.ConfigureServices(builder.Services, builder.Configuration);

//END GN

// begin API Service DI
builder.Services.AddScoped<INotebookFactory, NotebookFactory>();
// end API

// begin MVC Project services
////builder.Services.AddBlazoredLocalStorage();

////builder.Services.AddScoped<Bootstrap5.Services.BootstrapAppState>();

builder.Services.AddScoped<NotebookWrapper>();
builder.Services.AddSingleton<NoteEditTracker>();
builder.Services.AddScoped<PasswordResetCode>();
builder.Services.AddScoped<NoteSortSetting>();
builder.Services.AddScoped<NoteCardsFactory>();
builder.Services.AddScoped<NoteTaskList>();
builder.Services.AddScoped<LinkedTasks>();
builder.Services.AddScoped<ScratchpadSetting>();
builder.Services.AddScoped<ReviewSetting>();
builder.Services.AddScoped<RewardSetting>();
builder.Services.AddScoped<ExportedSettings>();
////builder.Services.AddScoped<NoteWrapper>();
////builder.Services.AddScoped<TrashWrapper>();
////builder.Services.AddSingleton<AppState>();

//once a day, or when the app starts if it is more than a day ago
builder.Services.AddScheduleTask<BackupDatabaseScheduleTask>("Back up the database", timeInterval: 24 * 60);
//does nothing without a second folder, or when it has all backups
builder.Services.AddScheduleTask<CopyBackupsScheduleTask>("Copy backups to the second folder", timeInterval: 60);
//once a day, like the backup
builder.Services.AddScheduleTask<EmptyTrashScheduleTask>($"Delete what was in the trash for {Trash.DAYS} days", timeInterval: 24 * 60);
//every hour, so the last one of a day is close to its end
builder.Services.AddScheduleTask<CountUsageScheduleTask>("Count what everyone has, for the reports", timeInterval: 60);
//once a day; the emails to the same person are two weeks apart
builder.Services.AddScheduleTask<InactiveAccountsScheduleTask>("Email inactive accounts, and delete them in the end", timeInterval: 24 * 60);
//most are sent right away; this is for the ones that couldn't be
builder.Services.AddScheduleTask<SendEmailsScheduleTask>("Send the emails that are waiting", timeInterval: 1);
builder.Services.AddAlerts();
// end MVC Project services

//load application settings
builder.Services.ConfigureApplicationSettings(builder);

//add services to the application and configure service provider
builder.Services.ConfigureApplicationServices(builder);

//everything needs a login, unless it is marked with [AllowAnonymous]
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

//POST, PUT and DELETE need the token that the forms contain (scripts can send it in the X-CSRF-TOKEN header),
//or for the API: a key that was made on the API keys page
builder.Services.AddApiKeys();

//everything belongs to one user, and is an error for the others
builder.Services.AddOwners();
builder.Services.AddLimits();

var app = builder.Build();

app.Services.UpdateForeverNoteDatabase();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
