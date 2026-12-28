using ForeverNote.Services.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace ForeverNote.API.Infrastructure.ApiKeys
{
    /// <summary>
    /// Signs in a program that sends "Authorization: Bearer" with one of the keys of <see cref="IApiKeyService"/>
    /// </summary>
    public class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SCHEME = "ApiKey";
        public const string FULL_ACCESS_CLAIM = "forevernote:full-access";
        public const string ALERTS_CLAIM = "forevernote:alerts";
        public const string KEY_NAME_CLAIM = "forevernote:key-name";
        private const string START = "Bearer ";

        private readonly IApiKeyService _apiKeyService;

        public ApiKeyAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IApiKeyService apiKeyService
        ) : base(options, logger, encoder)
        {
            _apiKeyService = apiKeyService;
        }

        /// <summary>
        /// Keys only work for the API, not for the pages
        /// </summary>
        public static bool IsFor(HttpRequest request)
        {
            return request.Path.StartsWithSegments("/api")
                && request.Headers.Authorization.ToString().StartsWith(START, StringComparison.OrdinalIgnoreCase);
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!IsFor(Request))
                return AuthenticateResult.NoResult();

            if (await _apiKeyService.Use(Request.Headers.Authorization.ToString()[START.Length..].Trim()) is not var (key, user))
                return AuthenticateResult.Fail("The key doesn't exist.");

            // The same ones as the login page gives, so the rest of the app finds the user
            var claims = new List<Claim>
            {
                Create(ClaimTypes.NameIdentifier, user.Id),
                Create(KEY_NAME_CLAIM, key.Name),
            };
            if (!string.IsNullOrEmpty(user.Username))
                claims.Add(Create(ClaimTypes.Name, user.Username));
            if (!string.IsNullOrEmpty(user.Email))
                claims.Add(Create(ClaimTypes.Email, user.Email));
            if (key.HasFullAccess)
                claims.Add(Create(FULL_ACCESS_CLAIM, "true"));
            if (key.HasFullAccess || key.CanSeeAlerts)
                claims.Add(Create(ALERTS_CLAIM, "true"));

            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, SCHEME)), SCHEME));

            static Claim Create(string type, string value) =>
                new(type, value, ClaimValueTypes.String, ForeverNoteCookieAuthenticationDefaults.ClaimsIssuer);
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.Headers.WWWAuthenticate = "Bearer";
            return base.HandleChallengeAsync(properties);
        }
    }
}
