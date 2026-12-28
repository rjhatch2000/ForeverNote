using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Globalization;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("alerts")]
    public class AlertsController : Controller
    {
        private readonly NoteAlertService _noteAlertService;
        private readonly INoteService _noteService;

        public AlertsController(NoteAlertService noteAlertService, INoteService noteService)
        {
            _noteAlertService = noteAlertService;
            _noteService = noteService;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return View(await _noteAlertService.GetAllAlerts());
        }

        /// <summary>
        /// For alerts.js: what to show now, and when to ask again
        /// </summary>
        [HttpGet("poll")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Poll()
        {
            await _noteAlertService.RingDue();
            var next = await _noteAlertService.GetNextTimeUtc();
            return Json(new
            {
                // Not the time itself: the clock of the browser can be different
                nextInMilliseconds = next == null ? (double?)null : Math.Max(0, (next.Value - DateTime.UtcNow).TotalMilliseconds),
                alerts = (await _noteAlertService.GetRinging()).Select(x => new
                {
                    id = x.Alert.Id,
                    // A number that JavaScript would round
                    ring = x.Alert.RangOnUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture),
                    noteId = x.Alert.NoteId,
                    title = string.IsNullOrWhiteSpace(x.Title) ? "(no title)" : x.Title,
                    message = x.Alert.Message ?? "",
                    time = x.Alert.RangOnUtc,
                    isShown = x.Alert.ShownOnUtc != null,
                    emailError = x.Alert.EmailError,
                }),
            });
        }

        [HttpPost("{id}/shown")]
        public async Task<IActionResult> Shown(string id, long ring)
        {
            if (GetTime(ring) is not { } time)
                return BadRequest();
            await _noteAlertService.SetShown(id, time);
            return NoContent();
        }

        [HttpPost("{id}/dismiss")]
        public async Task<IActionResult> Dismiss(string id, long ring)
        {
            if (GetTime(ring) is not { } time)
                return BadRequest();
            await _noteAlertService.Dismiss(id, time);
            return NoContent();
        }

        private static DateTime? GetTime(long ticks)
        {
            return ticks >= 0 && ticks <= DateTime.MaxValue.Ticks ? new DateTime(ticks, DateTimeKind.Utc) : null;
        }

        /// <summary>
        /// Adds an alert to a note, or changes one of its alerts
        /// </summary>
        /// <param name="id">Empty for a new one</param>
        /// <param name="time">On the clock of the browser</param>
        /// <returns>The list of alerts of the note</returns>
        [HttpPost("save")]
        public async Task<IActionResult> Save(string noteId, string id, string time, string timeZone, string message, string repeat, NoteAlertDelivery delivery)
        {
            if (await _noteService.GetNoteById(noteId, fromDB: true) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");
            if (!DateTime.TryParseExact(time, new[] { "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var localTime))
                return BadRequest("Enter a date and a time.");
            // It would silently be the first one
            if (ModelState.GetFieldValidationState(nameof(delivery)) == ModelValidationState.Invalid)
                return BadRequest("Choose how to tell you.");

            var alert = new NoteAlert { NoteId = note.Id, Message = message, Repeat = repeat, Delivery = delivery };
            if (!string.IsNullOrEmpty(id))
            {
                if ((await _noteAlertService.GetAlert(id))?.NoteId != note.Id)
                    return NotFound("This alert was removed.");
                alert.Id = id;
            }

            var error = await _noteAlertService.Save(alert, localTime, timeZone);
            return error == null ? PartialView("_NoteAlertList", note) : BadRequest(error);
        }

        [HttpPost("{id}/remove")]
        public async Task<IActionResult> Remove(string id)
        {
            await _noteAlertService.Remove(id);
            return NoContent();
        }
    }
}
