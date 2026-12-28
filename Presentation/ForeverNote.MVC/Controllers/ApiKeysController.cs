using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The keys that other programs use for the API
    /// </summary>
    [Authorize]
    [Route("settings/api-keys")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class ApiKeysController : Controller
    {
        private const string NEW_KEY = "NewApiKey";

        private readonly IApiKeyService _apiKeyService;

        public ApiKeysController(IApiKeyService apiKeyService)
        {
            _apiKeyService = apiKeyService;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        [HttpGet("")]
        public IActionResult Index()
        {
            // Only once: TempData forgets it after this
            return View(new ApiKeysViewModel { Keys = _apiKeyService.GetKeys(UserId), NewKey = TempData[NEW_KEY] as string, CanSeeAlerts = true });
        }

        [HttpPost("")]
        public async Task<IActionResult> Create(ApiKeysViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Keys = _apiKeyService.GetKeys(UserId);
                return View(nameof(Index), model);
            }

            TempData[NEW_KEY] = await _apiKeyService.Create(UserId, model.Name!.Trim(), model.HasFullAccess, model.CanSeeAlerts);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("alerts")]
        public async Task<IActionResult> Alerts(string id, bool canSeeAlerts)
        {
            await _apiKeyService.SetCanSeeAlerts(UserId, id, canSeeAlerts);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("delete")]
        public async Task<IActionResult> Delete(string id)
        {
            await _apiKeyService.Delete(UserId, id);
            return RedirectToAction(nameof(Index));
        }
    }
}
