using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The weekly review: a look at everything that would be forgotten otherwise
    /// </summary>
    [Authorize]
    [Route("tasks/review")]
    public class ReviewController : Controller
    {
        private const int DAYS_AHEAD = 7;
        private const int OLD_DAYS = 30;
        private const int OLD_ROWS = 10;

        private readonly ProjectService _projectService;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;
        private readonly NoteTaskList _noteTaskList;
        private readonly ReviewSetting _reviewSetting;

        public ReviewController(ProjectService projectService, INotebookService notebookService, INoteService noteService, NoteTaskList noteTaskList, ReviewSetting reviewSetting)
        {
            _projectService = projectService;
            _notebookService = notebookService;
            _noteService = noteService;
            _noteTaskList = noteTaskList;
            _reviewSetting = reviewSetting;
        }

        /// <param name="isAll">All old tasks, not only the first ones</param>
        [HttpGet("")]
        public async Task<IActionResult> Index(bool isAll = false)
        {
            var now = DateTime.UtcNow;
            var last = await _reviewSetting.GetLast();
            var lastDay = BrowserDay.GetToday(Request).AddDays(DAYS_AHEAD);

            var projects = await _projectService.GetProjects();
            var projectsById = projects.ToDictionary(x => x.Id);
            TaskRowViewModel GetRow(ProjectTask task) => new(task, projectsById.GetValueOrDefault(task.ProjectId ?? ""));

            var allTasks = await _projectService.GetTasks();
            var tasksByProject = allTasks.ToLookup(x => x.ProjectId ?? "");
            var openTasks = (await _projectService.GetOpenTasks()).Where(x => !x.IsWaitingOn).ToList();
            // The ones with a date come up by themselves
            var old = openTasks.Where(x => x.DueOn == null && x.UpdatedOnUtc < now.AddDays(-OLD_DAYS)).OrderBy(x => x.UpdatedOnUtc).ToList();
            var shownOld = isAll ? old : old.Take(OLD_ROWS).ToList();
            var inbox = await _notebookService.GetInbox();

            return View(new ReviewViewModel
            {
                LastReview = last,
                Done = await _projectService.GetDoneTasks(last ?? now.AddDays(-7)),
                Inbox = inbox,
                InboxNoteCount = inbox == null ? 0 : _noteService.GetNotebookNoteCount(inbox.Id, false),
                Dated = new TasksViewModel(await _noteTaskList.Get(x => x.DueOn <= lastDay), openTasks.Where(x => x.DueOn <= lastDay).Select(GetRow).ToList(), []),
                Waiting = (await _projectService.GetWaitingTasks()).Select(GetRow).ToList(),
                StuckProjects = projects
                    .Where(x => x.IsActive)
                    .Select(x => (Project: x, Reason: GetStuckReason(x, tasksByProject[x.Id].ToList(), projects.Where(y => y != x && y.IsPartOf(x.Id)).ToList())!))
                    .Where(x => x.Reason != null)
                    .ToList(),
                ProjectsOnHold = projects.Where(x => x.Status == ProjectStatus.OnHold).ToList(),
                Old = shownOld.Select(GetRow).ToList(),
                MoreOldCount = old.Count - shownOld.Count,
                NoPriorityCount = new TaskGridFilter { Priority = TaskPriority.None }.Apply(allTasks, projects).Count,
                NoEffortCount = new TaskGridFilter { Effort = TaskEffort.None }.Apply(allTasks, projects).Count,
            });
        }

        /// <param name="inside">The projects inside it</param>
        /// <returns>Null when there is something to do, now or when a repeating task comes back</returns>
        private static string? GetStuckReason(Project project, IList<ProjectTask> tasks, IList<Project> inside)
        {
            // Those need a next step themselves
            if (inside.Any(x => x.IsActive))
                return null;
            var open = tasks.Where(x => x.CompletedOnUtc == null).ToList();
            if (open.Any(x => !x.IsWaitingOn) || tasks.Any(x => x.ReadyOnUtc != null))
                return null;
            if (open.Count > 0)
                return "Everything is waiting";
            // Nothing to do is normal for one without an end
            return project.IsOngoing ? null : inside.Any(x => x.PathStatus == ProjectStatus.OnHold) ? "The rest is on hold" : tasks.Count + inside.Count == 0 ? "No tasks yet" : "Everything is done. Is it finished?";
        }

        [HttpPost("finish")]
        public async Task<IActionResult> Finish()
        {
            await _reviewSetting.SetLast(DateTime.UtcNow);
            return RedirectToAction(nameof(Finished));
        }

        [HttpGet("finished")]
        public IActionResult Finished() => View();
    }
}
