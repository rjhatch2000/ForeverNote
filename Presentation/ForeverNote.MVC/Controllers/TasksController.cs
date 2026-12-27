using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The unchecked items of all checklists. Not to be confused with ScheduleTasksController.
    /// </summary>
    [Authorize]
    [Route("tasks")]
    public class TasksController : Controller
    {
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;
        private readonly NoteTaskList _noteTaskList;

        public TasksController(
            INoteService noteService,
            NoteEditTracker noteEditTracker,
            NoteTaskList noteTaskList
        )
        {
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
            _noteTaskList = noteTaskList;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return View(await _noteTaskList.Get());
        }

        [HttpPost("SetDone")]
        public Task<IActionResult> SetDone(string noteId, int index, string text, bool isDone)
        {
            return Change(noteId, note => NoteBody.SetTaskDone(note, index, text, isDone));
        }

        /// <param name="dueOn">Like 2026-12-31, or empty to remove the date</param>
        /// <param name="repeat">How often it comes back, see <see cref="NoteBody.IsRepeat"/>, or empty</param>
        [HttpPost("SetDue")]
        public async Task<IActionResult> SetDue(string noteId, int index, string text, string dueOn, string repeat)
        {
            var date = NoteBody.ParseDueOn(dueOn);
            if (date == null && !string.IsNullOrEmpty(dueOn) || !string.IsNullOrEmpty(repeat) && !NoteBody.IsRepeat(repeat))
                return BadRequest();

            return await Change(noteId, note => NoteBody.SetTaskDue(note, index, text, date, repeat));
        }

        private async Task<IActionResult> Change(string noteId, Func<Note, bool> change)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await _noteService.GetNoteById(noteId, fromDB: true) is not { IsDeleted: false } note)
                return NotFound();
            if (!change(note))
                return Conflict();

            await _noteService.UpdateNoteAsync(note);

            return Json(new { taskCount = await _noteService.GetOpenTaskCountAsync() });
        }
    }
}
