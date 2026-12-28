using FluentValidation;
using FluentValidation.AspNetCore;
using ForeverNote.Core.Configuration;
using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Extensions;
using ForeverNote.Core.Infrastructure;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Core.Infrastructure.TypeSearch;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.WebEncoders;
using Newtonsoft.Json.Serialization;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Unicode;

namespace ForeverNote.Web.Common.Infrastructure
{
    /// <summary>
    /// Represents extensions of IServiceCollection
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Configure the application HTTP request pipeline
        /// </summary>
        /// <param name="application">Builder for configuring an application's request pipeline</param>
        public static void ConfigureRequestPipeline(this IApplicationBuilder application)
        {
            EngineContext.Current.ConfigureRequestPipeline(application);
        }

        /// <summary>
        /// Configure base application settings
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="builder">A builder for web applications and services</param>
        public static void ConfigureApplicationSettings(this IServiceCollection services,
            WebApplicationBuilder builder)
        {
            //let the operating system decide what TLS protocol version to use
            //see https://docs.microsoft.com/dotnet/framework/network-programming/tls
            ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;

            //////create default file provider
            ////CommonHelper.DefaultFileProvider = new ForeverNoteFileProvider(builder.Environment);

            //register type finder
            var typeFinder = new WebAppTypeFinder();
            Singleton<ITypeFinder>.Instance = typeFinder;
            services.AddSingleton<ITypeFinder>(typeFinder);

            //////add configuration parameters
            ////var configurations = typeFinder
            ////    .FindClassesOfType<IConfig>()
            ////    .Select(configType => (IConfig)Activator.CreateInstance(configType))
            ////    .ToList();

            ////foreach (var config in configurations)
            ////    builder.Configuration.GetSection(config.Name).Bind(config, options => options.BindNonPublicProperties = true);

            ////var appSettings = AppSettingsHelper.SaveAppSettings(configurations, CommonHelper.DefaultFileProvider, false);
            ////services.AddSingleton(appSettings);
        }

        /// <summary>
        /// Add services to the application and configure service provider
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="builder">A builder for web applications and services</param>
        public static void ConfigureApplicationServices(this IServiceCollection services,
            WebApplicationBuilder builder)
        {
            //add accessor to HttpContext
            services.AddHttpContextAccessor();

            //initialize plugins
            var mvcCoreBuilder = services.AddMvcCore();
            ////var pluginConfig = new PluginConfig();
            ////builder.Configuration.GetSection(nameof(PluginConfig)).Bind(pluginConfig, options => options.BindNonPublicProperties = true);
            ////mvcCoreBuilder.PartManager.InitializePlugins(pluginConfig);

            //create engine and configure service provider
            var engine = EngineContext.Create();

            engine.ConfigureServices(services, builder.Configuration);
        }

        /// <summary>
        /// Register HttpContextAccessor
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        public static void AddHttpContextAccessor(this IServiceCollection services)
        {
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        }

        /// <summary>
        /// Adds services required for anti-forgery support
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="config">Security config</param>
        public static void AddAntiForgery(this IServiceCollection services, SecurityConfig config)
        {
            //override cookie name
            _ = services.AddAntiforgery(options =>
            {
                options.Cookie = new CookieBuilder
                {
                    Name = $"{config.CookiePrefix}Antiforgery"
                };
                options.HeaderName = "X-CSRF-TOKEN";
                if (DataSettingsManager.DatabaseIsInstalled())
                {
                    //whether to allow the use of anti-forgery cookies from SSL protected page on the other store pages which are not
                    options.Cookie.SecurePolicy = config.CookieSecurePolicyAlways
                        ? CookieSecurePolicy.Always
                        : CookieSecurePolicy.SameAsRequest;
                }
            });
        }

        /// <summary>
        /// Adds services required for application session state
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="config">Security config</param>
        public static void AddHttpSession(this IServiceCollection services, SecurityConfig config)
        {
            _ = services.AddSession(options =>
            {
                options.Cookie = new CookieBuilder
                {
                    Name = $"{config.CookiePrefix}Session",
                    HttpOnly = true
                };
                if (DataSettingsManager.DatabaseIsInstalled())
                {
                    options.Cookie.SecurePolicy = config.CookieSecurePolicyAlways
                        ? CookieSecurePolicy.Always
                        : CookieSecurePolicy.SameAsRequest;
                }
            });
        }

        /////// <summary>
        /////// Adds services required for themes support
        /////// </summary>
        /////// <param name="services">Collection of service descriptors</param>
        ////public static void AddThemes(this IServiceCollection services)
        ////{
        ////    if (!DataSettingsManager.DatabaseIsInstalled())
        ////        return;

        ////    //themes support
        ////    services.Configure<RazorViewEngineOptions>(options =>
        ////    {
        ////        options.ViewLocationExpanders.Add(new ThemeViewLocationExpander());
        ////    });
        ////}

        /// <summary>
        /// Adds data protection services
        /// </summary>
        public static void AddForeverNoteDataProtection(this IServiceCollection services, IConfiguration configuration)
        {
            ////var redisConfig = new RedisConfig();
            ////configuration.GetSection("Redis").Bind(redisConfig);

            var azureConfig = new AzureConfig();
            configuration.GetSection("Azure").Bind(azureConfig);

            ////if (redisConfig.PersistKeysToRedis)
            ////{
            ////    services.AddDataProtection(opt => opt.ApplicationDiscriminator = "grandnode")
            ////        .PersistKeysToStackExchangeRedis(ConnectionMultiplexer.Connect(redisConfig.PersistKeysToRedisUrl));
            ////}
            ////else if (azureConfig.PersistKeysToAzureKeyVault || azureConfig.PersistKeysToAzureBlobStorage)
            ////{
            ////    if (azureConfig.PersistKeysToAzureKeyVault)
            ////        services.AddDataProtection()
            ////            // This blob must already exist before the application is run
            ////            .PersistKeysToAzureBlobStorage(azureConfig.PersistKeysAzureBlobStorageConnectionString,
            ////                azureConfig.DataProtectionContainerName, azureConfig.DataProtectionBlobName)
            ////            .ProtectKeysWithAzureKeyVault(new Uri(azureConfig.KeyIdentifier),
            ////                new DefaultAzureCredential());
            ////    else
            ////    {
            ////        services.AddDataProtection()
            ////            .PersistKeysToAzureBlobStorage(azureConfig.PersistKeysAzureBlobStorageConnectionString,
            ////                azureConfig.DataProtectionContainerName, azureConfig.DataProtectionBlobName);
            ////    }
            ////}
            ////else
            ////{
                var securityConfig = new SecurityConfig();
                configuration.GetSection("Security").Bind(securityConfig);

                var dataProtectionKeysPath = string.IsNullOrEmpty(securityConfig.KeyPersistenceLocation)
                    ? CommonPath.DataProtectionKeysPath
                    : securityConfig.KeyPersistenceLocation;
                var dataProtectionKeysFolder = new DirectoryInfo(dataProtectionKeysPath);

                //configure the data protection system to persist keys to the specified directory
                _ = services.AddDataProtection().PersistKeysToFileSystem(dataProtectionKeysFolder);
            ////}
        }

        /// <summary>
        /// Adds authentication service
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="configuration">Configuration</param>
        public static void AddForeverNoteAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var securityConfig = new SecurityConfig();
            configuration.GetSection("Security").Bind(securityConfig);

            //set default authentication schemes
            var authenticationBuilder = services.AddAuthentication(options =>
            {
                options.DefaultScheme = ForeverNoteCookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignInScheme = ForeverNoteCookieAuthenticationDefaults.ExternalAuthenticationScheme;
            });

            //add main cookie authentication
            _ = authenticationBuilder.AddCookie(ForeverNoteCookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name =
                    securityConfig.CookiePrefix + ForeverNoteCookieAuthenticationDefaults.AuthenticationScheme;
                options.Cookie.HttpOnly = true;
                options.LoginPath = ForeverNoteCookieAuthenticationDefaults.LoginPath;
                options.AccessDeniedPath = ForeverNoteCookieAuthenticationDefaults.AccessDeniedPath;

                options.Cookie.SecurePolicy = securityConfig.CookieSecurePolicyAlways
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;

                options.Events.OnValidatePrincipal = UserSessionValidator.Validate;
                //every open page asks for alerts all the time, that shouldn't keep someone signed in forever
                options.Events.OnCheckSlidingExpiration = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/alerts/poll"))
                        context.ShouldRenew = false;
                    return Task.CompletedTask;
                };
                //a login page is no use to API callers
                options.Events.OnRedirectToLogin = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    else
                        context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
            });

            //add external authentication
            _ = authenticationBuilder.AddCookie(ForeverNoteCookieAuthenticationDefaults.ExternalAuthenticationScheme, options =>
            {
                options.Cookie.Name = securityConfig.CookiePrefix +
                                      ForeverNoteCookieAuthenticationDefaults.ExternalAuthenticationScheme;
                options.Cookie.HttpOnly = true;
                options.LoginPath = ForeverNoteCookieAuthenticationDefaults.LoginPath;
                options.AccessDeniedPath = ForeverNoteCookieAuthenticationDefaults.AccessDeniedPath;
                options.Cookie.SecurePolicy = securityConfig.CookieSecurePolicyAlways
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
            });

            //register external authentication plugins now
            var typeSearcher = new TypeSearcher();
            var externalAuthConfigurations = typeSearcher.ClassesOfType<IAuthenticationBuilder>();
            var externalAuthInstances = externalAuthConfigurations
                ////.Where(PluginExtensions.OnlyInstalledPlugins)
                .Select(x => (IAuthenticationBuilder)Activator.CreateInstance(x))
                .OrderBy(x => x!.Priority);

            //add new Authentication
            foreach (var instance in externalAuthInstances)
                instance.AddAuthentication(authenticationBuilder, configuration);
        }

        /// <summary>
        /// Add and configure MVC for the application
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        /// <param name="configuration">Configuration</param>
        /// <returns>A builder for configuring MVC services</returns>
        public static IMvcBuilder AddForeverNoteMvc(this IServiceCollection services, IConfiguration configuration)
        {
            //add basic MVC feature
            var mvcBuilder = services.AddControllersWithViews();

            //add view localization
            _ = mvcBuilder.AddViewLocalization();

            var securityConfig = new SecurityConfig();
            configuration.GetSection("Security").Bind(securityConfig);

            ////if (securityConfig.EnableRuntimeCompilation) mvcBuilder.AddRazorRuntimeCompilation();

            if (securityConfig.UseHsts)
            {
                _ = services.AddHsts(options =>
                {
                    options.Preload = true;
                    options.IncludeSubDomains = true;
                });
            }

            if (securityConfig.UseHttpsRedirection)
            {
                _ = services.AddHttpsRedirection(options =>
                {
                    options.RedirectStatusCode = securityConfig.HttpsRedirectionRedirect;
                    options.HttpsPort = securityConfig.HttpsRedirectionHttpsPort;
                });
            }

            var appConfig = new AppConfig();
            configuration.GetSection("Application").Bind(appConfig);

            //use session-based temp data provider
            if (appConfig.UseSessionStateTempDataProvider)
            {
                _ = mvcBuilder.AddSessionStateTempDataProvider();
            }

            //Add fluentValidation
            _ = services.AddFluentValidationClientsideAdapters();
            var typeSearcher = new TypeSearcher();
            var assemblies = typeSearcher.GetAssemblies();
            _ = services.AddValidatorsFromAssemblies(assemblies);

            //MVC now serializes JSON with camel case names by default, use this code to avoid it
            _ = mvcBuilder.AddNewtonsoftJson(options =>
                options.SerializerSettings.ContractResolver = new DefaultContractResolver());

            //register controllers as services, it'll allow to override them
            _ = mvcBuilder.AddControllersAsServices();

            return mvcBuilder;
        }

        /// <summary>
        /// Add mini profiler service for the application
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        public static void AddForeverNoteMiniProfiler(this IServiceCollection services)
        {
            //whether database is already installed
            if (!DataSettingsManager.DatabaseIsInstalled())
                return;

            //add MiniProfiler services
            _ = services.AddMiniProfiler(options =>
            {
                _ = options.IgnoredPaths.Add("/api");
                _ = options.IgnoredPaths.Add("/odata");
                _ = options.IgnoredPaths.Add("/health/live");
                _ = options.IgnoredPaths.Add("/.well-known/pki-validation");
                //determine who can access the MiniProfiler results
                options.ResultsAuthorize = request =>
                    !request.HttpContext.RequestServices.GetRequiredService<PerformanceConfig>()
                        .DisplayMiniProfilerInPublicStore
                    ////||
                    ////request.HttpContext.RequestServices.GetRequiredService<IPermissionService>()
                    ////    .Authorize(StandardPermission.AccessAdminPanel).Result;
                    ;
            });
        }

        public static void AddSettings(this IServiceCollection services)
        {
            var typeSearcher = new TypeSearcher();
            var settings = typeSearcher.ClassesOfType<ISettings>();
            var instances = settings.Select(x => (ISettings)Activator.CreateInstance(x));
            foreach (var item in instances)
            {
                _ = services.AddScoped(item!.GetType(), (x) =>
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
        }

        public static void AddForeverNoteHealthChecks(this IServiceCollection services)
        {
            var hcBuilder = services.AddHealthChecks();
            _ = hcBuilder.AddCheck("self", () => HealthCheckResult.Healthy());
            _ = hcBuilder.AddDbContextCheck<ForeverNoteDbContext>("postgres-check", tags: new[] { "postgres" });
        }

        ////public static void AddHtmlMinification(this IServiceCollection services, IConfiguration configuration)
        ////{
        ////    var performanceConfig = new PerformanceConfig();
        ////    configuration.GetSection("Performance").Bind(performanceConfig);
        ////    if (performanceConfig.UseHtmlMinification)
        ////    {
        ////        // Add WebMarkupMin services
        ////        services.AddWebMarkupMin(options =>
        ////        {
        ////            options.AllowMinificationInDevelopmentEnvironment = true;
        ////            options.AllowCompressionInDevelopmentEnvironment = true;
        ////        })
        ////            .AddHtmlMinification(options =>
        ////            {
        ////                options.MinificationSettings.RemoveOptionalEndTags = false;

        ////                options.ExcludedPages = new List<IUrlMatcher> {
        ////                    new WildcardUrlMatcher("/swagger/*"),
        ////                    new WildcardUrlMatcher("/admin/*"),
        ////                    new ExactUrlMatcher("/admin")
        ////                };
        ////                options.CssMinifierFactory = new NUglifyCssMinifierFactory();
        ////                options.JsMinifierFactory = new NUglifyJsMinifierFactory();
        ////            })
        ////            .AddXmlMinification(options =>
        ////            {
        ////                options.ExcludedPages = new List<IUrlMatcher> {
        ////                    new WildcardUrlMatcher("/swagger/*"),
        ////                    new WildcardUrlMatcher("/admin/*"),
        ////                    new ExactUrlMatcher("/admin")
        ////                };
        ////            })
        ////            .AddHttpCompression(options =>
        ////            {
        ////                options.ExcludedPages = new List<IUrlMatcher> {
        ////                    new WildcardUrlMatcher("/swagger/*")
        ////                };
        ////                options.CompressorFactories = new List<ICompressorFactory> {
        ////                    new BuiltInBrotliCompressorFactory(new BuiltInBrotliCompressionSettings {
        ////                        Level = CompressionLevel.Fastest
        ////                    }),
        ////                    new DeflateCompressorFactory(new DeflateCompressionSettings {
        ////                        Level = CompressionLevel.Fastest
        ////                    }),
        ////                    new GZipCompressorFactory(new GZipCompressionSettings {
        ////                        Level = CompressionLevel.Fastest
        ////                    })
        ////                };
        ////            });
        ////    }

        ////    if (performanceConfig.HtmlMinificationErrors)
        ////        services.AddSingleton<IWmmLogger, WmmThrowExceptionLogger>();
        ////}

        ////public static void AddApplicationInsights(this IServiceCollection services, IConfiguration configuration)
        ////{
        ////    var applicationInsights = new ApplicationInsightsConfig();
        ////    configuration.GetSection("ApplicationInsights").Bind(applicationInsights);
        ////    if (applicationInsights.Enabled)
        ////    {
        ////        services.AddApplicationInsightsTelemetry();
        ////    }
        ////}

        /// <summary>
        /// Adds services for WebEncoderOptions
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        public static void AddWebEncoder(this IServiceCollection services)
        {
            if (!DataSettingsManager.DatabaseIsInstalled())
                return;

            _ = services.Configure<WebEncoderOptions>(options =>
            {
                options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All);
            });
        }

        /// <summary>
        /// Adds services for detection device
        /// </summary>
        /// <param name="services">Collection of service descriptors</param>
        public static void AddDetectionDevice(this IServiceCollection services)
        {
            _ = services.AddDetection();
        }
    }
}