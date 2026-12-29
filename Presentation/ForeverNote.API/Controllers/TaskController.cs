using ForeverNote.API.Infrastructure.ApiKeys;
using ForeverNote.API.Models;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.API.Controllers
{
    /// <summary>
    /// Adds tasks, for the browser plugin
    /// </summary>
    [Authorize]
    [Route("api/[controller]/[action]")]
    public class TaskController : ControllerBase
    {
        private readonly ProjectService _projectService;
        private readonly INoteService _noteService;

        public TaskController(ProjectService projectService, INoteService noteService)
        {
            _projectService = projectService;
            _noteService = noteService;
        }

        /// <summary>
        /// What a new task can have: the projects that aren't finished, the priorities and the efforts
        /// </summary>
        [HttpGet]
        [AllowAddNotesKey]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetChoices()
        {
            return Ok(new
            {
                Projects = (await _projectService.GetProjects())
                    .Where(x => x.PathStatus != ProjectStatus.Finished)
                    .Select(x => new { x.Id, Name = x.PathName, IsOnHold = x.PathStatus == ProjectStatus.OnHold }),
                Priorities = Enum.GetValues<TaskPriority>().Where(x => x != 0).Select(x => x.ToString()),
                Efforts = Enum.GetValues<TaskEffort>().Where(x => x != 0).Select(x => new { Name = x.ToString(), Minutes = TaskTime.GetMinutes(x) }),
            });
        }

        [HttpPost]
        [AllowAddNotesKey]
        public async Task<IActionResult> CreateTask([FromBody] TaskCreateModel? model)
        {
            // One line, because more of them would be more tasks. Postgres text can't contain \0.
            var title = (model?.Title ?? "").Replace("\0", "").ReplaceLineEndings(" ").Trim();
            if (title == "")
                return BadRequest("A task needs a title.");
            if (!TryGet(model!.Priority, out TaskPriority priority))
                return BadRequest("There is no such priority.");
            if (!TryGet(model.Effort, out TaskEffort effort))
                return BadRequest("There is no such effort.");
            var dueOn = NoteBody.ParseDueOn(model.DueOn);
            if (dueOn == null && !string.IsNullOrEmpty(model.DueOn))
                return BadRequest("The date has to be like 2026-12-31.");
            var hasNote = !string.IsNullOrEmpty(model.NoteId);
            if (hasNote && await _noteService.GetNoteById(model.NoteId, fromDB: true) is not { IsDeleted: false })
                return BadRequest("There is no such note.");

            var tasks = await _projectService.AddTasks(title, new ProjectTask
            {
                // It can be deleted since the program asked for the projects, and then the task is still worth keeping
                ProjectId = (await _projectService.GetProject(model.ProjectId ?? ""))?.Id ?? "",
                Description = (model.Description ?? "").Replace("\0", "").Trim(),
                Priority = priority,
                Effort = effort,
                IsToDo = model.IsToDo,
                NoteIds = hasNote ? [model.NoteId] : [],
            }, [(dueOn, null)]);
            return Ok(new { tasks[0].Id });
        }

        private static bool TryGet<T>(string? name, out T value) where T : struct, Enum
        {
            value = default;
            // Not a number, which would also be parsed
            return string.IsNullOrEmpty(name) || Enum.GetNames<T>().Contains(name) && Enum.TryParse(name, out value);
        }
    }
}
