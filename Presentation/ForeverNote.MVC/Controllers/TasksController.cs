using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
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
        private readonly NotebookWrapper _notebookWrapper;
        private readonly NoteEditTracker _noteEditTracker;
        private readonly NoteSortSetting _noteSortSetting;

        public TasksController(
            INoteService noteService,
            NotebookWrapper notebookWrapper,
            NoteEditTracker noteEditTracker,
            NoteSortSetting noteSortSetting
        )
        {
            _noteService = noteService;
            _notebookWrapper = notebookWrapper;
            _noteEditTracker = noteEditTracker;
            _noteSortSetting = noteSortSetting;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var notes = await _noteService.GetNotesWithChecklist(await _noteSortSetting.Get());
            var notebookNames = (await _notebookWrapper.GetNotebooks()).ToDictionary(x => x.Id, x => x.Name);

            return View(notes
                .Select(x => new NoteTasksViewModel
                {
                    Note = x,
                    NotebookName = notebookNames.GetValueOrDefault(x.NotebookId ?? ""),
                    Tasks = NoteBody.GetTasks(x.Body).Where(task => !task.IsDone).ToList(),
                })
                .Where(x => x.Tasks.Count > 0)
                .ToList());
        }

        [HttpPost("SetDone")]
        public Task<IActionResult> SetDone(string noteId, int index, string text, bool isDone)
        {
            return Change(noteId, note => NoteBody.SetTaskDone(note, index, text, isDone));
        }

        /// <param name="dueOn">Like 2026-12-31, or empty to remove the date</param>
        [HttpPost("SetDue")]
        public async Task<IActionResult> SetDue(string noteId, int index, string text, string dueOn)
        {
            var date = NoteBody.ParseDueOn(dueOn);
            if (date == null && !string.IsNullOrEmpty(dueOn))
                return BadRequest();

            return await Change(noteId, note => NoteBody.SetTaskDue(note, index, text, date));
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
