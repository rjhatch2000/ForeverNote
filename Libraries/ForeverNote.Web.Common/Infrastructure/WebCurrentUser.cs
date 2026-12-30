using ForeverNote.Core.Data;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace ForeverNote.Web.Common.Infrastructure
{
    /// <summary>
    /// The user of this request, signed in on the login page or with a key
    /// </summary>
    public class WebCurrentUser : ICurrentUser
    {
        // Of when this was made. The accessor has none anymore after the request, and then this would be the app itself.
        private readonly HttpContext? _httpContext;

        public WebCurrentUser(IHttpContextAccessor httpContextAccessor)
        {
            _httpContext = httpContextAccessor.HttpContext;
        }

        public bool IsRestricted => _httpContext != null;

        // Not remembered: the database is used before the user is known, to check a key
        public string? Id => _httpContext?.User.Identity?.IsAuthenticated == true ? _httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
    }
}
