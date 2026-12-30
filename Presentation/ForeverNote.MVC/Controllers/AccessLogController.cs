using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// What was done with the accounts, roles and settings
    /// </summary>
    [Authorize]
    [RequirePermission(Permission.ViewAccessLog)]
    [Route("settings/log")]
    public class AccessLogController : Controller
    {
        private const int MAX_PAGE = 100_000;

        private readonly AccessLog _accessLog;

        public AccessLogController(AccessLog accessLog)
        {
            _accessLog = accessLog;
        }

        [HttpGet("")]
        public IActionResult Index(int page = 1)
        {
            page = Math.Clamp(page, 1, MAX_PAGE);
            var (entries, hasMore) = _accessLog.GetPage(page);
            return View(new AccessLogViewModel(entries, page, hasMore));
        }
    }
}
