using ForeverNote.API.Infrastructure.Owners;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// For who has a role that allows this. On a controller and one of its actions, both are needed.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class RequirePermissionAttribute(Permission permission) : Attribute, IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (!await context.HttpContext.RequestServices.GetRequiredService<CurrentAccount>().Can(permission))
                context.Result = AccessDenied.GetResult(context.HttpContext, "None of your roles allows this. An administrator can change that.");
        }
    }
}
