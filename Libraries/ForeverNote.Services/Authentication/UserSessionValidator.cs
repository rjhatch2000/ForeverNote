using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ForeverNote.Services.Authentication
{
    /// <summary>
    /// Login cookies are valid for a long time, so check on each request that the user may still use them:
    /// disabling or deleting a user, or changing the password, ends the existing logins.
    /// </summary>
    public static class UserSessionValidator
    {
        public const string PasswordStampClaimType = "forevernote:password-stamp";

        public static string PasswordStamp(User user)
        {
            return user.PasswordChangeDateUtc.HasValue
                ? new DateTimeOffset(user.PasswordChangeDateUtc.Value).ToUnixTimeMilliseconds().ToString()
                : "0";
        }

        public static async Task Validate(CookieValidatePrincipalContext context)
        {
            var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var userService = context.HttpContext.RequestServices.GetRequiredService<IUserService>();
            var user = await userService.GetUserById(id);

            if (user != null && user.Active && !user.Deleted &&
                context.Principal.FindFirstValue(PasswordStampClaimType) == PasswordStamp(user))
            {
                await userService.UpdateLastActivity(user);
                return;
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
        }
    }
}
