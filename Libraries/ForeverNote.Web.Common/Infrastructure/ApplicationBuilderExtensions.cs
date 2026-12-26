using ForeverNote.Core;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Logging;
using ForeverNote.Core.Extensions;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Core.Infrastructure.Endpoints;
using ForeverNote.Core.Infrastructure.TypeSearch;
using ForeverNote.Services.Logging;
using ForeverNote.Web.Common.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;
using WebMarkupMin.AspNetCoreLatest;

namespace ForeverNote.Web.Common.Infrastructure
{
    /// <summary>
    /// Represents extensions of IApplicationBuilder
    /// </summary>
    public static class ApplicationBuilderExtensions
    {
        /// <summary>
        /// Add exception handling
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteExceptionHandler(this IApplicationBuilder application)
        {
            var serviceProvider = application.ApplicationServices;
            var appConfig = serviceProvider.GetRequiredService<AppConfig>();
            var hostingEnvironment = serviceProvider.GetRequiredService<IWebHostEnvironment>();
            var useDetailedExceptionPage = appConfig.DisplayFullErrorStack || hostingEnvironment.IsDevelopment();
            if (useDetailedExceptionPage)
            {
                //get detailed exceptions for developing and testing purposes
                _ = application.UseDeveloperExceptionPage();
            }
            else
            {
                //or use special exception handler
                _ = application.UseExceptionHandler("/errorpage.htm");
            }

            //log errors
            _ = application.UseExceptionHandler(handler =>
            {
                handler.Run(async context =>
                {
                    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                    if (exception == null)
                        return;

                    string authHeader = context.Request.Headers["Authorization"];
                    var apiRequest = authHeader != null && authHeader.Split(' ')[0] == "Bearer";
                    if (apiRequest)
                    {
                        await context.Response.WriteAsync(exception.Message);
                        return;
                    }
                    try
                    {
                        //check whether database is installed
                        if (DataSettingsManager.DatabaseIsInstalled())
                        {
                            var logger = context.RequestServices.GetRequiredService<ILogger>();
                            //get current customer
                            var workContext = context.RequestServices.GetRequiredService<IWorkContext>();
                            _ = logger.InsertLog(
                                    LogLevel.Error,
                                    exception.Message,
                                    exception.ToString(),
                                    user: workContext.CurrentUser,
                                    ipAddress: context.Connection.RemoteIpAddress?.ToString(),
                                    pageUrl: context.Request.GetDisplayUrl(),
                                    referrerUrl: context.Request.GetTypedHeaders().Referer?.ToString()
                                );
                            //log error
                            logger.Error(exception.Message, exception, workContext.CurrentUser);
                        }
                    }
                    finally
                    {
                        //rethrow the exception to show the error page
                        throw exception;
                    }
                });
            });
        }

        /// <summary>
        /// Adds a special handler that checks for responses with the 404 status code that do not have a body
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UsePageNotFound(this IApplicationBuilder application)
        {
            _ = application.UseStatusCodePages(async context =>
            {
                //handle 404 Not Found
                if (context.HttpContext.Response.StatusCode == 404)
                {
                    string authHeader = context.HttpContext.Request.Headers[HeaderNames.Authorization];
                    var apiRequest = authHeader != null && authHeader.Split(' ')[0] == JwtBearerDefaults.AuthenticationScheme;

                    var contentTypeProvider = new FileExtensionContentTypeProvider();
                    var staticResource = contentTypeProvider.TryGetContentType(context.HttpContext.Request.Path, out _);

                    if (!apiRequest && !staticResource)
                    {
                        const string location = "/page-not-found";
                        context.HttpContext.Response.Redirect(context.HttpContext.Request.PathBase + location);
                    }
                    var commonSettings = context.HttpContext.RequestServices.GetRequiredService<CommonSettings>();
                    if (commonSettings.Log404Errors)
                    {
                        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger>();
                        //get current customer
                        var workContext = context.HttpContext.RequestServices.GetRequiredService<IWorkContext>();
                        _ = logger.InsertLog(LogLevel.Error,
                            $"Error 404. The requested page ({context.HttpContext.Request.GetDisplayUrl()}) was not found",
                            user: workContext.CurrentUser,
                            ipAddress: context.HttpContext.Connection.RemoteIpAddress?.ToString(),
                            pageUrl: context.HttpContext.Request.GetDisplayUrl(),
                            referrerUrl: context.HttpContext.Request.GetTypedHeaders().Referer?.ToString());
                    }
                }
                await Task.CompletedTask;
            });
        }

        /// <summary>
        /// Adds a special handler that checks for responses with the 400 status code (bad request)
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseBadRequestResult(this IApplicationBuilder application)
        {
            _ = application.UseStatusCodePages(context =>
            {
                //handle 400 (Bad request)
                if (context.HttpContext.Response.StatusCode != StatusCodes.Status400BadRequest)
                    return Task.CompletedTask;

                string authHeader = context.HttpContext.Request.Headers[HeaderNames.Authorization];
                var apiRequest = authHeader != null && authHeader.Split(' ')[0] == JwtBearerDefaults.AuthenticationScheme;

                if (apiRequest) return Task.CompletedTask;
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger>();
                var workContext = context.HttpContext.RequestServices.GetRequiredService<IWorkContext>();
                _ = logger.InsertLog(LogLevel.Error, "Error 400. Bad request", null, user: workContext.CurrentUser,
                    ipAddress: context.HttpContext.Connection.RemoteIpAddress?.ToString(),
                    pageUrl: context.HttpContext.Request.GetDisplayUrl(),
                    referrerUrl: context.HttpContext.Request.GetTypedHeaders().Referer?.ToString());
                return Task.CompletedTask;
            });
        }

        /// <summary>
        /// Configure authentication
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteAuthentication(this IApplicationBuilder application)
        {
            _ = application.UseAuthentication();
            _ = application.UseAuthorization();
        }

        /// <summary>
        /// Configure MVC endpoint
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteEndpoints(this IApplicationBuilder application)
        {
            _ = application.UseEndpoints(endpoints =>
            {
                var typeSearcher = endpoints.ServiceProvider.GetRequiredService<ITypeSearcher>();
                var endpointProviders = typeSearcher.ClassesOfType<IEndpointProvider>();
                var instances = endpointProviders
                    ////.Where(PluginExtensions.OnlyInstalledPlugins)
                    .Select(endpointProvider => (IEndpointProvider)Activator.CreateInstance(endpointProvider))
                    .OrderByDescending(endpointProvider => endpointProvider!.Priority);

                foreach (var endpointProvider in instances)
                    endpointProvider?.RegisterEndpoint(endpoints);
            });
        }

        /// <summary>
        /// Configure MVC endpoint
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteDetection(this IApplicationBuilder application)
        {
            _ = application.UseDetection();
        }

        /// <summary>
        /// Configure static file serving
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        /// <param name="appConfig">AppConfig</param>
        public static void UseForeverNoteStaticFiles(this IApplicationBuilder application, AppConfig appConfig)
        {
            //static files
            _ = application.UseStaticFiles(new StaticFileOptions
            {

                OnPrepareResponse = ctx =>
                {
                    if (!string.IsNullOrEmpty(appConfig.StaticFilesCacheControl))
                        ctx.Context.Response.Headers.Append(HeaderNames.CacheControl, appConfig.StaticFilesCacheControl);
                }

            });

            //themes
            if (Directory.Exists(CommonPath.ThemePath))
                _ = application.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(CommonPath.ThemePath),
                    RequestPath = new PathString("/Themes"),
                    OnPrepareResponse = ctx =>
                    {
                        if (!string.IsNullOrEmpty(appConfig.StaticFilesCacheControl))
                            ctx.Context.Response.Headers.Append(HeaderNames.CacheControl, appConfig.StaticFilesCacheControl);
                    }
                });

            //plugins
            if (Directory.Exists(CommonPath.PluginsPath))
                _ = application.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(CommonPath.PluginsPath),
                    RequestPath = new PathString("/Plugins"),
                    OnPrepareResponse = ctx =>
                    {
                        if (!string.IsNullOrEmpty(appConfig.StaticFilesCacheControl))
                            ctx.Context.Response.Headers.Append(HeaderNames.CacheControl, appConfig.StaticFilesCacheControl);
                    }
                });

        }

        /// <summary>
        /// Create and configure MiniProfiler service
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseProfiler(this IApplicationBuilder application)
        {
            //whether database is already installed
            if (!DataSettingsManager.DatabaseIsInstalled())
                return;

            var performanceConfig = application.ApplicationServices.GetRequiredService<PerformanceConfig>();
            //whether MiniProfiler should be displayed
            if (performanceConfig.DisplayMiniProfilerInPublicStore)
            {
                _ = application.UseMiniProfiler();
            }
        }

        /// <summary>
        /// Save log application started
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void LogApplicationStarted(this IApplicationBuilder application)
        {
            //whether database is already installed
            if (!DataSettingsManager.DatabaseIsInstalled())
                return;

            var serviceProvider = application.ApplicationServices;
            var logger = serviceProvider.GetRequiredService<ILogger>();
            logger.Information("Application started");
        }

        /// <summary>
        /// Configure UseForwardedHeaders
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteForwardedHeaders(this IApplicationBuilder application)
        {
            _ = application.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            });
        }

        /// <summary>
        /// Configure Health checks
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseForeverNoteHealthChecks(this IApplicationBuilder application)
        {
            ////_ = application.UseHealthChecks("/health/live");
        }

        /// <summary>
        /// Configures the default security headers for your application.
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseDefaultSecurityHeaders(this IApplicationBuilder application)
        {
            var policyCollection = new HeaderPolicyCollection()
                .AddXssProtectionBlock()
                .AddFrameOptionsDeny()
                .AddContentTypeOptionsNoSniff()
                .AddStrictTransportSecurityMaxAgeIncludeSubDomains(maxAgeInSeconds: 60 * 60 * 24 * 365) // max-age = one year in seconds
                .AddReferrerPolicyStrictOriginWhenCrossOrigin()
                .AddContentSecurityPolicy(builder =>
                {
                    _ = builder.AddUpgradeInsecureRequests();
                    _ = builder.AddDefaultSrc().Self();
                    _ = builder.AddConnectSrc().From("*");
                    _ = builder.AddFontSrc().From("*");
                    _ = builder.AddFrameAncestors().From("*");
                    _ = builder.AddFrameSrc().From("*");
                    _ = builder.AddMediaSrc().From("*");
                    _ = builder.AddImgSrc().From("*").Data();
                    _ = builder.AddObjectSrc().From("*");
                    _ = builder.AddScriptSrc().From("*").UnsafeInline().UnsafeEval();
                    _ = builder.AddStyleSrc().From("*").UnsafeEval().UnsafeInline();
                })
                .AddPermissionsPolicy(builder =>
                {
                    _ = builder.AddAutoplay().Self();
                    _ = builder.AddCamera().Self();
                    _ = builder.AddEncryptedMedia().Self();
                    _ = builder.AddFullscreen().All();
                    _ = builder.AddGeolocation().Self();
                    _ = builder.AddGyroscope().None();
                    _ = builder.AddMagnetometer().None();
                    _ = builder.AddMicrophone().Self();
                    _ = builder.AddMidi().None();
                    _ = builder.AddPayment().Self();
                    _ = builder.AddPictureInPicture().None();
                    _ = builder.AddSyncXHR().None();
                    _ = builder.AddUsb().None();
                })
                .RemoveServerHeader();

            _ = application.UseSecurityHeaders(policyCollection);
        }

        /// <summary>
        /// Use WebMarkupMin for your application.
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void UseHtmlMinification(this IApplicationBuilder application)
        {
            _ = application.UseWebMarkupMin();
        }

        /////// <summary>
        /////// Configure middleware checking whether database is installed
        /////// </summary>
        /////// <param name="application">Builder for configuring an application's request pipeline</param>
        ////public static void UseInstallUrl(this IApplicationBuilder application)
        ////{
        ////    _ = application.UseMiddleware<InstallUrlMiddleware>();
        ////}

        /////// <summary>
        /////// Configures whether use or not the Header X-Powered-By and its value.
        /////// </summary>
        /////// <param name="application">Builder for configuring an application's request pipeline</param>
        ////public static void UsePoweredBy(this IApplicationBuilder application)
        ////{
        ////    _ = application.UseMiddleware<PoweredByMiddleware>();
        ////}

    }
}
