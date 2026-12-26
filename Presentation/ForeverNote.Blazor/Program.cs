using Blazored.LocalStorage;
using ForeverNote.API.Factories.Notebooks;
using ForeverNote.Blazor.Services;
using ForeverNote.Web.Common.Infrastructure;
using MassTransit;
using System.Text.Json;
using System.Text.Json.Serialization;
using StartupBase = ForeverNote.Core.Infrastructure.StartupBase;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddMemoryCache();
////builder.Services.AddSingleton<DataHolder>();

//BEGIN GN
//add configuration
builder.Host.UseDefaultServiceProvider((_, options) =>
{
    options.ValidateScopes = false;
    options.ValidateOnBuild = false;
});

builder.Services.AddMemoryCache(); //TODO: Added to get this to work (?)

builder.Services.AddMediator();

builder.Host.ConfigureAppConfiguration((hostingContext, config) =>
{
    _ = config.SetBasePath(hostingContext.HostingEnvironment.ContentRootPath);
    _ = config.AddJsonFile("App_Data/appsettings.json", optional: false, reloadOnChange: true);
    _ = config.AddEnvironmentVariables();
    if (args != null)
    {
        _ = config.AddCommandLine(args);
        var settings = config.Build();
        var appsettings = settings["appsettings"];
        var param = settings["Directory"];
        if (!string.IsNullOrEmpty(appsettings) && !string.IsNullOrEmpty(param))
            _ = config.AddJsonFile($"App_Data/{param}/appsettings.json", optional: false, reloadOnChange: true);
    }
});

//////create logger
////Log.Logger = new LoggerConfiguration().ReadFrom.Configuration(builder.Configuration).CreateLogger();

//add services
StartupBase.ConfigureServices(builder.Services, builder.Configuration);

//END GN

// begin API Service DI
builder.Services.AddScoped<INotebookFactory, NotebookFactory>();
// end API

// begin blazor services
builder.Services.AddBlazoredLocalStorage();

builder.Services.AddScoped<Bootstrap5.Services.BootstrapAppState>();

builder.Services.AddScoped<NotebookWrapper>();
builder.Services.AddScoped<NoteWrapper>();
builder.Services.AddScoped<TrashWrapper>();
builder.Services.AddSingleton<AppState>();
builder.Services.AddSingleton<CookieManager>();
// end blazor services

//load application settings
builder.Services.ConfigureApplicationSettings(builder);
            
//add services to the application and configure service provider
builder.Services.ConfigureApplicationServices(builder);

var app = builder.Build();
app.ConfigureRequestPipeline();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

////app.UseRouting();

app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

//request pipeline
StartupBase.ConfigureRequestPipeline(app, builder.Environment);

app.Run();
