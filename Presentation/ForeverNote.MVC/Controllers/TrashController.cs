using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("Trash")]
    public class TrashController : Controller
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;
        private readonly ITrashService _trashService;
        private readonly NoteCardsFactory _noteCardsFactory;
        private readonly ProjectService _projectService;
        private readonly LinkedTasks _linkedTasks;

        public TrashController(
            NotebookWrapper notebookWrapper,
            INotebookService notebookService,
            INoteService noteService,
            ITrashService trashService,
            NoteCardsFactory noteCardsFactory,
            ProjectService projectService,
            LinkedTasks linkedTasks
        )
        {
            _notebookWrapper = notebookWrapper;
            _notebookService = notebookService;
            _noteService = noteService;
            _trashService = trashService;
            _noteCardsFactory = noteCardsFactory;
            _projectService = projectService;
            _linkedTasks = linkedTasks;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return View(new TrashViewModel(await _noteCardsFactory.Get(NoteListKind.Trash), await _projectService.GetDeletedProjects(), await _projectService.GetDeletedTasks()));
        }

        [HttpGet("{noteId}")]
        public async Task<IActionResult> Note(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            return note == null ? RedirectToAction(nameof(Index)) : View(note);
        }

        [HttpPost("Restore")]
        public async Task<IActionResult> Restore(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            if (note == null)
                return RedirectToAction(nameof(Index));

            note.IsDeleted = false;
            // The notebook may have been deleted in the meantime
            if (string.IsNullOrEmpty(note.NotebookId) || await _notebookService.GetNotebookById(note.NotebookId) == null)
                note.NotebookId = (await _notebookService.GetOrCreateInbox()).Id;
            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            return Redirect($"/notes/note/{note.Id}");
        }

        [HttpPost("DeleteForever")]
        public async Task<IActionResult> DeleteForever(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            if (note != null)
                await _noteService.DeleteNote(note);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost("Empty")]
        public new async Task<IActionResult> Empty()
        {
            foreach (var note in await _trashService.GetNotes())
                await _noteService.DeleteNote(note);
            await _projectService.EmptyTrash();

            return RedirectToAction(nameof(Index));
        }

        [HttpPost("RestoreProject")]
        public async Task<IActionResult> RestoreProject(string id)
        {
            var project = await _projectService.RestoreProject(id);
            // Their lines in notes were ordinary ones in the meantime
            foreach (var task in project == null ? [] : await _projectService.GetTasksIn(id))
                _ = await _linkedTasks.Update(task);
            return project == null ? RedirectToAction(nameof(Index)) : Redirect($"/projects/{project.Id}");
        }

        [HttpPost("RestoreTask")]
        public async Task<IActionResult> RestoreTask(string id)
        {
            var task = await _projectService.RestoreTask(id);
            if (task != null)
                _ = await _linkedTasks.Update(task);
            return task == null ? RedirectToAction(nameof(Index)) : Redirect($"/projects/tasks/{task.Id}");
        }

        [HttpPost("DeleteProjectForever")]
        public async Task<IActionResult> DeleteProjectForever(string id)
        {
            await _projectService.DeleteProjectForever(id);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("DeleteTaskForever")]
        public async Task<IActionResult> DeleteTaskForever(string id)
        {
            await _projectService.DeleteTaskForever(id);
            return RedirectToAction(nameof(Index));
        }

        private async Task<Note?> GetDeletedNote(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId, isDeleted: true);
            return note?.IsDeleted == true ? note : null;
        }
    }
}
