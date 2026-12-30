using ForeverNote.API.Infrastructure.Owners;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// For what is about the whole app, and not about the notes of one user
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class AdministratorOnlyAttribute : Attribute, IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (!await context.HttpContext.RequestServices.GetRequiredService<CurrentAccount>().IsAdmin())
                context.Result = AccessDenied.GetResult(context.HttpContext, "Only the administrator can do this.");
        }
    }
}
