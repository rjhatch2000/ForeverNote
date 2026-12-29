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
    /// Pages that are made for paper, without the menu
    /// </summary>
    [Authorize]
    [Route("print")]
    public class PrintController : Controller
    {
        private readonly INoteService _noteService;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly ProjectService _projectService;
        private readonly BingoService _bingoService;

        public PrintController(INoteService noteService, NotebookWrapper notebookWrapper, ProjectService projectService, BingoService bingoService)
        {
            _noteService = noteService;
            _notebookWrapper = notebookWrapper;
            _projectService = projectService;
            _bingoService = bingoService;
        }

        [HttpGet("note/{id}")]
        public async Task<IActionResult> Note(string id)
        {
            if (await _noteService.GetNoteById(id, fromDB: true) is not { IsDeleted: false } note)
                return Redirect("/notes");

            return View(new PrintNoteViewModel(
                note,
                (await _notebookWrapper.GetPath(note.NotebookId))?.Select(x => x.Name).ToList() ?? [],
                GetRows(await _projectService.GetTasksOfNote(id), await _projectService.GetProjects())));
        }

        [HttpGet("project/{id}")]
        public async Task<IActionResult> Project(string id)
        {
            var project = await _projectService.GetProject(id);
            if (project == null)
                return Redirect("/projects");

            var tasks = GetRows(await _projectService.GetTasksIn(id), []).ToLookup(x => (x.Task.ProjectId, IsDone: x.Task.CompletedOnUtc != null));
            PrintProjectPart GetPart(Project project) => new(project, tasks[(project.Id, false)].ToList(), tasks[(project.Id, true)].OrderByDescending(x => x.Task.CompletedOnUtc).ToList());
            return View(new PrintProjectViewModel(GetPart(project), (await _projectService.GetProjects()).Where(x => x.Id != id && x.IsPartOf(id)).Select(GetPart).ToList()));
        }

        /// <summary>
        /// What the grid shows with this filter
        /// </summary>
        [HttpGet("tasks")]
        public async Task<IActionResult> Tasks(TaskGridFilter filter)
        {
            var projects = await _projectService.GetProjects();
            var rows = GetRows(filter.Apply(await _projectService.GetTasks(), projects), projects);
            IList<(string?, IList<TaskRowViewModel>)> groups = filter.Sort == TaskGridSort.Project
                ? rows.GroupBy(x => x.Project?.Id).Select(x => ((string?)(x.First().Project?.PathName ?? "No project"), (IList<TaskRowViewModel>)x.Select(y => y with { Project = null }).ToList())).ToList()
                : [(null, rows)];
            return View(new PrintTasksViewModel(groups, "/tasks/grid" + Request.QueryString));
        }

        /// <summary>
        /// The daily tasks for a week, to check on paper
        /// </summary>
        [HttpGet("daily")]
        public async Task<IActionResult> Daily()
        {
            var today = BrowserDay.GetToday(Request);
            return View(new PrintDailyViewModel(await _projectService.GetDailyTasks(), Enumerable.Range(0, 7).Select(today.AddDays).ToList()));
        }

        [HttpGet("bingo")]
        public async Task<IActionResult> Bingo()
        {
            var state = await _bingoService.GetState();
            return state == null ? Redirect("/hat/bingo") : View(new PrintBingoViewModel(state, (await _projectService.GetTask(state.Card.RewardId ?? ""))?.Title));
        }

        private static List<TaskRowViewModel> GetRows(IList<ProjectTask> tasks, IList<Project> projects)
        {
            var projectsById = projects.ToDictionary(x => x.Id);
            return tasks.Select(x => new TaskRowViewModel(x, projectsById.GetValueOrDefault(x.ProjectId ?? ""))).ToList();
        }
    }
}
