using ForeverNote.API.Factories.Notebooks;
using ForeverNote.API.Infrastructure.Owners;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//BEGIN GN
//add configuration
builder.Services.AddMemoryCache(); //TODO: Added to get this to work (?)

var config = builder.Configuration;
_ = config.SetBasePath(builder.Environment.ContentRootPath);
_ = config.AddJsonFile("App_Data/appsettings.json", optional: false, reloadOnChange: true);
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
ForeverNote.Core.Infrastructure.StartupBase.ConfigureServices(builder.Services, builder.Configuration);

//END GN

// API Service DI
builder.Services.AddScoped<INotebookFactory, NotebookFactory>();
builder.Services.AddOwners();
builder.Services.AddLimits();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    _ = app.UseSwagger();
    _ = app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
