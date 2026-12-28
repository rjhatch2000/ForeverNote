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
    /// Draws a task at random. There can be several hats, each with its own choice of tasks.
    /// </summary>
    [Authorize]
    [Route("hat")]
    public class HatController : Controller
    {
        // Instead of the id of a project
        public const string NO_PROJECT = "none";

        private readonly HatService _hatService;
        private readonly ProjectService _projectService;
        private readonly INoteService _noteService;
        private readonly LinkedTasks _linkedTasks;
        private readonly RewardSetting _rewardSetting;

        public HatController(HatService hatService, ProjectService projectService, INoteService noteService, LinkedTasks linkedTasks, RewardSetting rewardSetting)
        {
            _hatService = hatService;
            _projectService = projectService;
            _noteService = noteService;
            _linkedTasks = linkedTasks;
            _rewardSetting = rewardSetting;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return Redirect($"/hat/{(await _hatService.GetLastHat()).Id}");
        }

        /// <summary>
        /// A coin to flip and dice to roll. The browser does all of it.
        /// </summary>
        [HttpGet("coin")]
        public IActionResult Coin() => View();

        /// <param name="done">The task that was just done</param>
        [HttpGet("{id}")]
        public async Task<IActionResult> Hat(string id, string? done)
        {
            var hat = await _hatService.GetHat(id);
            if (hat == null)
                return RedirectToAction(nameof(Index));

            var tasks = await _hatService.GetTasks(hat, BrowserDay.GetToday(Request));
            // It can be done or changed on another page
            var task = tasks.FirstOrDefault(x => x.Id == hat.TaskId);
            var doneTask = await _projectService.GetTask(done ?? "");
            return View(new HatViewModel(
                hat,
                await _hatService.GetHats(),
                TaskText.Get(hat, await _projectService.GetProjects()),
                tasks.Count,
                task,
                task == null ? null : await _projectService.GetProject(task.ProjectId),
                await _noteService.GetNotesByIds([.. task?.NoteIds ?? []]),
                await _hatService.GetRestingTasks(hat),
                doneTask?.CompletedOnUtc == null ? null : doneTask,
                doneTask != null && await _rewardSetting.IsEarnedBy(doneTask, await _projectService.GetProject(doneTask.ProjectId))));
        }

        [HttpGet("new")]
        public async Task<IActionResult> New()
        {
            return View("Edit", new EditHatViewModel(new Hat(), true, await _projectService.GetProjects()));
        }

        [HttpGet("{id}/edit")]
        public async Task<IActionResult> Edit(string id)
        {
            var hat = await _hatService.GetHat(id);
            return hat == null ? RedirectToAction(nameof(Index)) : View(new EditHatViewModel(hat, false, await _projectService.GetProjects()));
        }

        /// <param name="id">Empty for a new hat</param>
        [HttpPost("save")]
        public async Task<IActionResult> Save(string? id, string? name, string[]? projectIds, TaskPriority[]? priorities, TaskEffort[]? efforts, bool? isToDo, bool? isReward, bool? isRepeating)
        {
            var isNew = string.IsNullOrEmpty(id);
            var hat = isNew ? new Hat() : await _hatService.GetHat(id!);
            if (hat == null)
                return RedirectToAction(nameof(Index));

            // Postgres text can't contain \0
            name = (name ?? "").Replace("\0", "").Trim();
            if (name == "" && isNew)
                return RedirectToAction(nameof(New));
            if (name != "")
                hat.Name = name;
            var projects = (await _projectService.GetProjects()).Select(x => x.Id).ToHashSet();
            hat.ProjectIds = (projectIds ?? []).Where(x => x == NO_PROJECT || projects.Contains(x)).Select(x => x == NO_PROJECT ? "" : x).ToList();
            hat.Priorities = (priorities ?? []).Select(x => (int)x).ToList();
            hat.Efforts = (efforts ?? []).Select(x => (int)x).ToList();
            hat.IsToDo = isToDo;
            hat.IsReward = isReward;
            hat.IsRepeating = isRepeating;
            hat.SkippedTaskIds = [];
            await _hatService.SaveHat(hat);

            return Redirect($"/hat/{hat.Id}");
        }

        [HttpPost("delete")]
        public async Task<IActionResult> Delete(string id)
        {
            await _hatService.DeleteHat(id);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("draw")]
        public async Task<IActionResult> Draw(string id, bool isSkip)
        {
            if (await _hatService.GetHat(id) is { } hat)
                await _hatService.Draw(hat, BrowserDay.GetToday(Request), isSkip);

            return Redirect($"/hat/{id}");
        }

        /// <summary>
        /// The task is done, so draw the next one
        /// </summary>
        [HttpPost("done")]
        public async Task<IActionResult> Done(string id, string taskId, string? timeZone)
        {
            var hat = await _hatService.GetHat(id);
            var task = await _projectService.GetTask(taskId);
            if (hat == null || task == null)
                return Redirect($"/hat/{id}");

            await SetDone(task, true, timeZone);
            await _hatService.Draw(hat, BrowserDay.GetToday(Request));

            return Redirect($"/hat/{id}?done={task.Id}");
        }

        /// <summary>
        /// It wasn't done after all, so it is the drawn one again
        /// </summary>
        [HttpPost("undo")]
        public async Task<IActionResult> Undo(string id, string taskId, string? timeZone)
        {
            var hat = await _hatService.GetHat(id);
            var task = await _projectService.GetTask(taskId);
            if (hat != null && task != null)
            {
                await SetDone(task, false, timeZone);
                hat.TaskId = task.Id;
                await _hatService.SaveHat(hat);
            }
            return Redirect($"/hat/{id}");
        }

        private async Task SetDone(ProjectTask task, bool isDone, string? timeZone)
        {
            await _projectService.SetDone(task, isDone, TaskRepeat.FindTimeZone(timeZone));
            await _projectService.SaveTask(task);
            _ = await _linkedTasks.Update(task);
        }
    }
}
