using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The tasks in columns, by how far they are
    /// </summary>
    [Authorize]
    [Route("tasks/board")]
    public class BoardController : Controller
    {
        // Of each user: with projects of someone else it would only give an error
        private string CookieName => $"boardFilter-{User.FindFirstValue(ClaimTypes.NameIdentifier)}";
        // Browsers don't keep a cookie of more than 4 KB
        private const int MAX_COOKIE_LENGTH = 3000;

        private readonly ProjectService _projectService;
        private readonly TaskChangeService _taskChangeService;
        private readonly LinkedTasks _linkedTasks;
        private readonly INoteService _noteService;
        private readonly RewardSetting _rewardSetting;

        public BoardController(ProjectService projectService, TaskChangeService taskChangeService, LinkedTasks linkedTasks, INoteService noteService, RewardSetting rewardSetting)
        {
            _projectService = projectService;
            _taskChangeService = taskChangeService;
            _linkedTasks = linkedTasks;
            _noteService = noteService;
            _rewardSetting = rewardSetting;
        }

        /// <param name="filter">Whether to use the other values, instead of the ones of the last time</param>
        /// <param name="project">Ids of projects, or <see cref="TaskBoard.NO_PROJECT"/></param>
        [HttpGet("")]
        public async Task<IActionResult> Index(bool filter, string[]? project, string[]? tag)
        {
            var url = BoardViewModel.GetUrl([], []);
            if (!filter && Request.Cookies[CookieName] is { } last && last.StartsWith(url + "&"))
                return Redirect(last);

            var projects = await _projectService.GetProjects();
            var board = new TaskBoard(await _projectService.GetTasks(), projects, project?.Where(x => x != null) ?? [], tag?.Where(x => x != null) ?? []);
            url = BoardViewModel.GetUrl(board.ProjectIds, board.Tags);
            if (url.Length > MAX_COOKIE_LENGTH || board.ProjectIds.Count + board.Tags.Count == 0)
                Response.Cookies.Delete(CookieName);
            else
                Response.Cookies.Append(CookieName, url, new CookieOptions { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax });

            var open = board.All.Where(x => x.CompletedOnUtc == null).ToList();
            // A task also counts for the projects that its project is part of
            var counts = open.SelectMany(x => board.GetProject(x) is { } y ? y.GetPath().Select(z => z.Id).Where(y.IsActiveIn) : [TaskBoard.NO_PROJECT]).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
            BoardChoice GetProjectChoice(string id, string name) => new(id, name, counts.GetValueOrDefault(id), board.ProjectIds.Contains(id));
            // The tags of what is on the board, and the chosen ones, or those couldn't be switched off
            var tags = open.Where(x => board.IsActive(x) || board.IsChosen(x)).SelectMany(board.GetTags)
                .GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Select(x => new BoardChoice(x.Key, x.Key, x.Count(), board.Tags.Contains(x.Key, StringComparer.OrdinalIgnoreCase)))
                .ToList();
            tags.AddRange(board.Tags.Where(x => !tags.Any(y => y.Name.Equals(x, StringComparison.OrdinalIgnoreCase))).Select(x => new BoardChoice(x, x, 0, true)));

            return View(new BoardViewModel(
                board,
                projects.Where(x => x.PathStatus != ProjectStatus.Finished || board.ProjectIds.Contains(x.Id))
                    .Select(x => GetProjectChoice(x.Id, x.PathName + (x.IsActive ? "" : $" ({TaskText.Get(x.PathStatus).ToLowerInvariant()})")))
                    .Append(GetProjectChoice(TaskBoard.NO_PROJECT, "No project"))
                    .ToList(),
                tags.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList()));
        }

        /// <summary>
        /// Adds tasks to a column, in such a way that the filter shows them
        /// </summary>
        /// <param name="titles">One for each line</param>
        /// <param name="tags">The ones of the filter, separated by commas</param>
        [HttpPost("add")]
        public async Task<IActionResult> Add(string? titles, string? projectId, string? tags, TaskStage stage)
        {
            if (!ModelState.IsValid || !Enum.IsDefined(stage) || stage == TaskStage.Done)
                return BadRequest();
            var project = await _projectService.GetProject(projectId ?? "");
            if (project == null && !string.IsNullOrEmpty(projectId))
                return NotFound();

            var newTags = await _taskChangeService.ParseTags(tags);
            // Then the filter shows it already
            if (project?.PathTags.Intersect(newTags, StringComparer.OrdinalIgnoreCase).Any() == true)
                newTags = [];
            var task = new ProjectTask { ProjectId = project?.Id ?? "", Tags = newTags };
            TaskBoard.SetStage(task, stage);
            if ((await _projectService.AddTasks(titles, task)).Count == 0)
                return BadRequest();
            return Json(new { taskCount = await _noteService.GetOpenTaskCountAsync(), tags = newTags });
        }

        /// <summary>
        /// Puts a task in another column
        /// </summary>
        [HttpPost("move")]
        public async Task<IActionResult> Move(string id, string stage, string? timeZone)
        {
            var result = await _taskChangeService.Change([id], TaskField.Stage, stage, TaskRepeat.FindTimeZone(timeZone));
            if (result == null)
                return BadRequest();
            if (result.Tasks.Count == 0)
                return NotFound();

            var task = result.Tasks[0];
            return await ShowChange(result, await _rewardSetting.IsEarnedBy(task, await _projectService.GetProject(task.ProjectId)));
        }

        [HttpPost("undo")]
        public async Task<IActionResult> Undo(string undoId)
        {
            var result = await _taskChangeService.Undo(undoId);
            return result == null ? NotFound() : await ShowChange(result, false);
        }

        private async Task<IActionResult> ShowChange(TaskChangeResult result, bool hasEarnedReward)
        {
            // The lines of notes that became these tasks
            foreach (var task in result.Tasks)
                _ = await _linkedTasks.Update(task);

            return Json(new { undoId = result.UndoId, taskCount = await _noteService.GetOpenTaskCountAsync(), hasEarnedReward });
        }
    }
}
