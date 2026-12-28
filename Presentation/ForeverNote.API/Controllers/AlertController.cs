using ForeverNote.API.Infrastructure.ApiKeys;
using ForeverNote.Services.Alerts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.API.Controllers
{
    /// <summary>
    /// The alerts that go off, for the browser plugin
    /// </summary>
    [Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SCHEME)]
    [AllowAlertsKey]
    [Route("api/[controller]")]
    public class AlertController : ControllerBase
    {
        private readonly NoteAlertService _noteAlertService;

        public AlertController(NoteAlertService noteAlertService)
        {
            _noteAlertService = noteAlertService;
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Get() => Ok(await _noteAlertService.Poll());

        /// <summary>
        /// The program showed the alert, so it doesn't have to be emailed
        /// </summary>
        [HttpPost("{id}/shown")]
        public async Task<IActionResult> Shown(string id, long ring)
        {
            if (NoteAlertService.GetTime(ring) is not { } time)
                return BadRequest();
            await _noteAlertService.SetShown(id, time);
            return Ok(new { });
        }

        [HttpPost("{id}/dismiss")]
        public async Task<IActionResult> Dismiss(string id, long ring)
        {
            if (NoteAlertService.GetTime(ring) is not { } time)
                return BadRequest();
            await _noteAlertService.Dismiss(id, time);
            return Ok(new { });
        }
    }
}
