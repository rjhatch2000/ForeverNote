using ForeverNote.Core.Data;
using ForeverNote.Core.Extensions;
using ForeverNote.MVC.Areas.Install.Controllers;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using System.Net;
using System.Reflection;

namespace ForeverNote.MVC.Areas.Install
{
    /// <summary>
    /// A small app that runs before the real one, as long as that doesn't know its database. It only has the install
    /// page. The services of the real app need a database, and are chosen when it starts.
    /// </summary>
    public static class InstallApp
    {
        /// <summary>Tells the script of the page that it still talks to this app, and not to the real one</summary>
        public const string HEADER = "X-ForeverNote-Install";

        /// <summary>
        /// Shows the install page when it is needed, and waits until it is finished
        /// </summary>
        /// <returns>False when the program has to stop</returns>
        public static async Task<bool> Run(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            _ = builder.Configuration
                .AddJsonFile("App_Data/appsettings.json", optional: true)
                .AddEnvironmentVariables()
                .AddCommandLine(args);

            CommonPath.BaseDirectory = builder.Environment.ContentRootPath;
            if (builder.Configuration["Directory"] is { Length: > 0 } directory)
                CommonPath.Param = directory;
            if (IsInstalled(builder.Configuration))
                return true;

            _ = builder.Services.AddSingleton<Installer>();
            _ = builder.Services.AddAntiforgery(options => options.Cookie.Name = "ForeverNote.Install");
            _ = builder.Services
                .AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
                .ConfigureApplicationPartManager(manager =>
                {
                    foreach (var provider in manager.FeatureProviders.OfType<ControllerFeatureProvider>().ToList())
                        _ = manager.FeatureProviders.Remove(provider);
                    manager.FeatureProviders.Add(new OnlyInstallController());
                });

            await using var app = builder.Build();
            _ = app.Use(OnlyThisComputer);
            _ = app.UseStaticFiles();
            _ = app.UseRouting();
            _ = app.MapControllerRoute("install", "{**path}", new { area = "Install", controller = "Install", action = "Index" });
            app.Logger.LogWarning("ForeverNote doesn't have a database yet. Open it in a browser on this computer to set it up.");

            // Afterwards the services are gone
            var installer = app.Services.GetRequiredService<Installer>();
            // IIS allows one app in a process. It starts the program again for the next request.
            var isIis = app.Services.GetRequiredService<IServer>().GetType().Name == "IISHttpServer";
            await app.RunAsync();

            if (!installer.IsFinished)
                return false; // Stopped with Ctrl+C

            _ = DataSettingsManager.LoadSettings(reloadSettings: true);
            return !isIis;
        }

        private static bool IsInstalled(IConfiguration configuration)
        {
            return !string.IsNullOrEmpty(configuration["Advanced:DbConnectionString"])
                || configuration.GetValue<bool>("Database:UseLiteDb")
                || DataSettingsManager.LoadSettings().IsValid();
        }

        /// <summary>
        /// The first one who opens the page chooses the password, so that can't be anyone on the network. The name in
        /// the address is checked too: another website can let its own name point to this computer.
        /// </summary>
        private static async Task OnlyThisComputer(HttpContext context, RequestDelegate next)
        {
            var host = context.Request.Host.Host;
            var isLocalName = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);
            var remoteAddress = context.Connection.RemoteIpAddress;
            if (remoteAddress?.IsIPv4MappedToIPv6 == true)
                remoteAddress = remoteAddress.MapToIPv4();
            if (!isLocalName || remoteAddress == null || !IPAddress.IsLoopback(remoteAddress))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync("ForeverNote isn't set up yet. That is only possible on the computer that it runs on, with an address that starts with http://localhost.");
                return;
            }

            context.Response.Headers[HEADER] = "1";
            await next(context);
        }

        private sealed class OnlyInstallController : IApplicationFeatureProvider<ControllerFeature>
        {
            public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
            {
                feature.Controllers.Add(typeof(InstallController).GetTypeInfo());
            }
        }
    }
}
