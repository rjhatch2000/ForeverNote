using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The tasks of all projects, and the unchecked items of all checklists. Not to be confused with ScheduleTasksController.
    /// </summary>
    [Authorize]
    [Route("tasks")]
    public class TasksController : Controller
    {
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;
        private readonly NoteTaskList _noteTaskList;
        private readonly ProjectService _projectService;
        private readonly TaskChangeService _taskChangeService;
        private readonly LinkedTasks _linkedTasks;
        private readonly HatService _hatService;

        public TasksController(
            INoteService noteService,
            NoteEditTracker noteEditTracker,
            NoteTaskList noteTaskList,
            ProjectService projectService, TaskChangeService taskChangeService, LinkedTasks linkedTasks, HatService hatService
        )
        {
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
            _noteTaskList = noteTaskList;
            _projectService = projectService;
            _taskChangeService = taskChangeService;
            _linkedTasks = linkedTasks;
            _hatService = hatService;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var projects = await _projectService.GetProjects();
            return View(new TasksViewModel(
                await _noteTaskList.Get(),
                GetRows(await _projectService.GetOpenTasks(), projects),
                projects));
        }

        [HttpGet("daily")]
        public async Task<IActionResult> Daily()
        {
            var projects = await _projectService.GetProjects();
            return View(new DailyTasksViewModel(GetRows(await _projectService.GetDailyTasks(), projects), BrowserDay.GetToday(Request), projects));
        }

        [HttpGet("waiting")]
        public async Task<IActionResult> Waiting()
        {
            return View(GetRows(await _projectService.GetWaitingTasks(), await _projectService.GetProjects()));
        }

        // Someone with little time has no use for a long list
        private const int TIME_ROWS = 10;

        /// <summary>
        /// What can be done in the time that someone has
        /// </summary>
        /// <param name="isAll">Not only the best ones</param>
        [HttpGet("time")]
        public async Task<IActionResult> Time(int minutes = 15, bool isAll = false)
        {
            var today = BrowserDay.GetToday(Request);
            var projects = await _projectService.GetProjects();
            var tasks = await _hatService.GetTasks(today);
            var fitting = TaskTime.Fit(tasks, projects, minutes, today).ToList();
            var shown = isAll ? fitting : fitting.Take(TIME_ROWS).ToList();
            return View(new TaskTimeViewModel(minutes, GetRows(shown, projects), fitting.Count - shown.Count, tasks.Count(x => x.Effort == TaskEffort.None)));
        }

        private const int GRID_ROWS = 100;

        /// <summary>
        /// All tasks in a table, to change many of them
        /// </summary>
        [HttpGet("grid")]
        public async Task<IActionResult> Grid(TaskGridFilter filter)
        {
            var projects = await _projectService.GetProjects();
            var tasks = filter.Apply(await _projectService.GetTasks(), projects);
            return View(new TaskGridViewModel(filter, tasks.Select(x => x.Id).ToList(), new TaskGridRowsViewModel(tasks.Take(GRID_ROWS).ToList(), projects)));
        }

        /// <summary>
        /// More rows of the table
        /// </summary>
        /// <param name="ids">Separated by commas</param>
        [HttpPost("grid/rows")]
        public async Task<IActionResult> GridRows(string? ids)
        {
            return PartialView("_GridRows", await GetGridRows(Split(ids)));
        }

        /// <param name="ids">The tasks to change, separated by commas</param>
        /// <param name="rowIds">The ones among them that the page shows, separated by commas</param>
        /// <param name="value">See <see cref="TaskChangeService.Change"/></param>
        [HttpPost("grid/change")]
        public async Task<IActionResult> ChangeInGrid(string? ids, string? rowIds, TaskField field, string? value, string? timeZone)
        {
            var result = ModelState.IsValid ? await _taskChangeService.Change(Split(ids), field, value ?? "", TaskRepeat.FindTimeZone(timeZone)) : null;
            if (result == null)
                return BadRequest();

            var message = field == TaskField.Deleted ? $"{Count(result.Tasks.Count)} moved to the trash." : $"{Count(result.Tasks.Count)} changed.";
            if (result.SkippedCount > 0)
                message += $" {Count(result.SkippedCount)} skipped: daily tasks have days instead of a due date.";
            return await ShowChange(result, rowIds, message);
        }

        [HttpPost("grid/undo")]
        public async Task<IActionResult> UndoInGrid(string? undoId, string? rowIds)
        {
            var result = await _taskChangeService.Undo(undoId ?? "");
            return result == null ? NotFound() : await ShowChange(result, rowIds, $"{Count(result.Tasks.Count)} changed back.");
        }

        private async Task<IActionResult> ShowChange(TaskChangeResult result, string? rowIds, string message)
        {
            // The lines of notes that became these tasks
            foreach (var task in result.Tasks.Where(x => x.NoteIds.Count > 0 && !x.IsDeleted))
                _ = await _linkedTasks.Update(task);

            return PartialView("_GridRows", await GetGridRows(Split(rowIds)) with
            {
                Message = message,
                UndoId = result.UndoId,
                OpenTaskCount = await _noteService.GetOpenTaskCountAsync(),
            });
        }

        private async Task<TaskGridRowsViewModel> GetGridRows(string[] ids)
        {
            var tasks = (await _projectService.GetTasksById(ids)).ToDictionary(x => x.Id);
            return new TaskGridRowsViewModel(ids.Distinct().Where(tasks.ContainsKey).Select(x => tasks[x]).ToList(), await _projectService.GetProjects());
        }

        // As one value, because a form can't have thousands of them
        private static string[] Split(string? ids) => (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);

        private static string Count(int count) => count == 1 ? "1 task" : $"{count:N0} tasks";

        private static IList<TaskRowViewModel> GetRows(IList<ProjectTask> tasks, IList<Project> projects)
        {
            var projectsById = projects.ToDictionary(x => x.Id);
            return tasks.Select(x => new TaskRowViewModel(x, projectsById.GetValueOrDefault(x.ProjectId ?? ""))).ToList();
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
