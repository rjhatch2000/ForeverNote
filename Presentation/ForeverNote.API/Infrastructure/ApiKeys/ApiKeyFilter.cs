using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ForeverNote.API.Infrastructure.ApiKeys
{
    /// <summary>
    /// Keeps a key without full access to what it is for. Requests without a key that change something need the token
    /// that the forms contain, like with <see cref="AutoValidateAntiforgeryTokenAttribute"/>. With a key they don't:
    /// another website can make the browser send the cookie of the login, but not a key.
    /// </summary>
    public class ApiKeyFilter : IAsyncAuthorizationFilter, IAntiforgeryPolicy, IOrderedFilter
    {
        private readonly IAntiforgery _antiforgery;

        public ApiKeyFilter(IAntiforgery antiforgery)
        {
            _antiforgery = antiforgery;
        }

        // After [Authorize], just like the one of MVC
        public int Order => 1000;

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.AuthenticationType == ApiKeyAuthenticationHandler.SCHEME)
            {
                var metadata = context.ActionDescriptor.EndpointMetadata;
                if (!user.HasClaim(x => x.Type == ApiKeyAuthenticationHandler.FULL_ACCESS_CLAIM)
                    && !metadata.OfType<AllowAddNotesKeyAttribute>().Any()
                    && !(metadata.OfType<AllowAlertsKeyAttribute>().Any() && user.HasClaim(x => x.Type == ApiKeyAuthenticationHandler.ALERTS_CLAIM)))
                    context.Result = new ForbidResult(ApiKeyAuthenticationHandler.SCHEME);
                return;
            }

            var method = context.HttpContext.Request.Method;
            if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method)
                || !context.IsEffectivePolicy<IAntiforgeryPolicy>(this))
                return;

            try
            {
                await _antiforgery.ValidateRequestAsync(context.HttpContext);
            }
            catch (AntiforgeryValidationException)
            {
                context.Result = new AntiforgeryValidationFailedResult();
            }
        }
    }
}
