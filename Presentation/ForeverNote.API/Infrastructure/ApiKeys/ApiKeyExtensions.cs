using ForeverNote.Services.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.API.Infrastructure.ApiKeys
{
    public static class ApiKeyExtensions
    {
        /// <summary>
        /// Lets other programs use the API with a key, and protects everything else that changes something with a token
        /// </summary>
        public static void AddApiKeys(this IServiceCollection services)
        {
            _ = services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SCHEME, null);

            // A request with a key never uses the cookie, even if the browser sends it too
            _ = services.PostConfigure<CookieAuthenticationOptions>(ForeverNoteCookieAuthenticationDefaults.AuthenticationScheme, options =>
                options.ForwardDefaultSelector = context =>
                    ApiKeyAuthenticationHandler.IsFor(context.Request) ? ApiKeyAuthenticationHandler.SCHEME : null);

            _ = services.Configure<MvcOptions>(options => options.Filters.Add<ApiKeyFilter>(1000));
        }
    }
}
