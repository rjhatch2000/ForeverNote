using ForeverNote.API.Infrastructure.ApiKeys;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ForeverNote.API.Controllers
{
    [Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SCHEME)]
    [Route("api/[controller]")]
    public class KeyController : ControllerBase
    {
        /// <summary>
        /// Lets a program check that its key works, and what it can do with it
        /// </summary>
        [HttpGet]
        [AllowAddNotesKey]
        public IActionResult Get()
        {
            return Ok(new
            {
                Name = User.FindFirstValue(ApiKeyAuthenticationHandler.KEY_NAME_CLAIM),
                Email = User.FindFirstValue(ClaimTypes.Email),
                HasFullAccess = User.HasClaim(x => x.Type == ApiKeyAuthenticationHandler.FULL_ACCESS_CLAIM),
                CanSeeAlerts = User.HasClaim(x => x.Type == ApiKeyAuthenticationHandler.ALERTS_CLAIM),
            });
        }
    }
}
