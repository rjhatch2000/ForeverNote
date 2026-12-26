using ForeverNote.Core.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Web.Common.Infrastructure;
using ForeverNote.Web.Common.Routing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace ForeverNote.Web.Common.Startup
{
    /// <summary>
    /// Represents object for the configuring common features and middleware on application startup
    /// </summary>
    public class ForeverNoteCommonStartup : IStartupApplication
    {
        /// <summary>
        /// Add and configure any of the middleware
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="configuration">Configuration root of the application</param>
        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            var securityConfig = new SecurityConfig();
            configuration.GetSection("Security").Bind(securityConfig);

            //add settings
            services.AddSettings();

            //compression
            _ = services.AddResponseCompression();

            //add options feature
            _ = services.AddOptions();

            //add HTTP session state feature
            services.AddHttpSession(securityConfig);

            //add anti-forgery
            services.AddAntiForgery(securityConfig);

            //add localization
            _ = services.AddLocalization();

            //////add theme support
            ////services.AddThemes();

            //add WebEncoderOptions
            services.AddWebEncoder();

            //add detection device
            services.AddDetectionDevice();

            //add routing
            _ = services.AddRouting(options =>
            {
                options.ConstraintMap["lang"] = typeof(LanguageParameterTransformer);
            });

            //add data protection
            services.AddForeverNoteDataProtection(configuration);
        }

        /// <summary>
        /// Configure the using of added middleware
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        /// <param name="webHostEnvironment">WebHostEnvironment</param>
        public void Configure(IApplicationBuilder application, IWebHostEnvironment webHostEnvironment)
        {
            var serviceProvider = application.ApplicationServices;
            var appConfig = serviceProvider.GetRequiredService<AppConfig>();
            var performanceConfig = serviceProvider.GetRequiredService<PerformanceConfig>();
            var securityConfig = serviceProvider.GetRequiredService<SecurityConfig>();

            //add HealthChecks
            application.UseForeverNoteHealthChecks();

            //default security headers
            if (securityConfig.UseDefaultSecurityHeaders)
            {
                application.UseDefaultSecurityHeaders();
            }

            //use hsts
            if (securityConfig.UseHsts)
            {
                _ = application.UseHsts();
            }
            //enforce HTTPS in ASP.NET Core
            if (securityConfig.UseHttpsRedirection)
            {
                _ = application.UseHttpsRedirection();
            }

            //compression
            if (performanceConfig.UseResponseCompression)
            {
                //gzip by default
                _ = application.UseResponseCompression();
            }

            //Add webMarkupMin
            if (performanceConfig.UseHtmlMinification)
            {
                application.UseHtmlMinification();
            }

            //use static files feature
            application.UseForeverNoteStaticFiles(appConfig);

            //////check whether database is installed
            ////if (!performanceConfig.IgnoreInstallUrlMiddleware)
            ////    application.UseInstallUrl();

            //use HTTP session
            _ = application.UseSession();

            //////use powered by
            ////if (!performanceConfig.IgnoreUsePoweredByMiddleware)
            ////    application.UsePoweredBy();

            // Write streamlined request completion events, instead of the more verbose ones from the framework.
            // To use the default framework request logging instead, remove this line and set the "Microsoft"
            // level in app settings json to "Information".
            if (appConfig.UseSerilogRequestLogging)
                _ = application.UseSerilogRequestLogging();

            //add responsive middleware (for detection)
            application.UseForeverNoteDetection();

            //use routing
            _ = application.UseRouting();

        }

        /// <summary>
        /// Gets order of this startup configuration implementation
        /// </summary>
        public int Priority => 100;
        public bool BeforeConfigure => true;

    }
}
