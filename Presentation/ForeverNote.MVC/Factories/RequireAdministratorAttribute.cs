using ForeverNote.API.Infrastructure.Owners;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// For what no permission allows, only the role Administrator
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class RequireAdministratorAttribute : Attribute, IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (await context.HttpContext.RequestServices.GetRequiredService<CurrentAccount>().Get() is not { IsAdministrator: true })
                context.Result = AccessDenied.GetResult(context.HttpContext, "Only an administrator can do this.");
        }
    }
}
