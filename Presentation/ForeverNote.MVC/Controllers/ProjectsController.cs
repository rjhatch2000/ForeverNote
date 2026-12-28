using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Projects and their tasks. The page with the tasks of all projects is in TasksController.
    /// </summary>
    [Authorize]
    [Route("projects")]
    public class ProjectsController : Controller
    {
        private readonly ProjectService _projectService;
        private readonly INoteService _noteService;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly LinkedTasks _linkedTasks;

        public ProjectsController(ProjectService projectService, INoteService noteService, NotebookWrapper notebookWrapper, LinkedTasks linkedTasks)
        {
            _projectService = projectService;
            _noteService = noteService;
            _notebookWrapper = notebookWrapper;
            _linkedTasks = linkedTasks;
        }

        // Postgres text can't contain \0
        private static string Clean(string? text) => (text ?? "").Replace("\0", "").Trim();

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var tasks = (await _projectService.GetTasks()).ToLookup(x => x.ProjectId ?? "");
            var projects = await _projectService.GetProjects();
            return View(new ProjectsViewModel(
                projects.Select(x => ProjectService.Summarize(x, tasks[x.Id])).ToList(),
                tasks[""].Count(x => x.CompletedOnUtc == null)));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Project(string id)
        {
            var project = await _projectService.GetProject(id);
            if (project == null)
                return RedirectToAction(nameof(Index));

            var tasks = await _projectService.GetTasks(id);
            return View(new ProjectViewModel(
                ProjectService.Summarize(project, tasks),
                (await _notebookWrapper.GetPathNames()).TryGetValue(project.NotebookId ?? "", out var name) ? name : null,
                tasks));
        }

        [HttpGet("new")]
        public async Task<IActionResult> New()
        {
            return View("Edit", await GetEditModel(new Project(), isNew: true));
        }

        [HttpGet("{id}/edit")]
        public async Task<IActionResult> Edit(string id)
        {
            var project = await _projectService.GetProject(id);
            return project == null ? RedirectToAction(nameof(Index)) : View(await GetEditModel(project, isNew: false));
        }

        private async Task<EditProjectViewModel> GetEditModel(Project project, bool isNew)
        {
            // Copies, because the list is cached. The first one is the {root}.
            var notebooks = (await _notebookWrapper.GetNotebookSelectList())
                .Select(x => new SelectListItem(x.Value == "" ? "None" : x.Text, x.Value, x.Value == (project.NotebookId ?? "")))
                .ToList();
            return new EditProjectViewModel(project, isNew, notebooks);
        }

        /// <param name="id">Empty for a new project</param>
        [HttpPost("save")]
        public async Task<IActionResult> Save(string? id, string? name, string? description, ProjectStatus status, bool isOngoing, TaskPriority priority, bool isReward, string? notebookId)
        {
            var isNew = string.IsNullOrEmpty(id);
            var project = isNew ? new Project() : await _projectService.GetProject(id!);
            if (project == null)
                return RedirectToAction(nameof(Index));

            name = Clean(name);
            if (name == "" && isNew)
                return RedirectToAction(nameof(New));
            if (name != "")
                project.Name = name;
            project.Description = Clean(description);
            project.Status = status;
            project.IsOngoing = isOngoing;
            project.Priority = priority;
            project.IsReward = isReward;
            project.NotebookId = Clean(notebookId);
            await _projectService.SaveProject(project);

            return Redirect($"/projects/{project.Id}" + (isNew ? "#add-tasks" : ""));
        }

        [HttpPost("delete")]
        public async Task<IActionResult> Delete(string id)
        {
            var project = await _projectService.GetProject(id);
            if (project != null)
                await _projectService.DeleteProject(project);

            return RedirectToAction(nameof(Index));
        }

        [HttpGet("tasks/{id}")]
        public async Task<IActionResult> Task(string id)
        {
            var task = await _projectService.GetTask(id);
            return task == null ? Redirect("/tasks") : View(new EditTaskViewModel(task, await _projectService.GetProjects(), await GetNotes(task)));
        }

        // Without the ones that are in the trash or gone
        private async Task<TaskNotesViewModel> GetNotes(ProjectTask task)
        {
            return new TaskNotesViewModel(await _noteService.GetNotesByIds([.. task.NoteIds]), await _notebookWrapper.GetPathNames());
        }

        /// <summary>
        /// The notes that a task can be linked to
        /// </summary>
        /// <param name="q">What to search, or empty for the recent ones</param>
        [HttpGet("tasks/{id}/notes")]
        public async Task<IActionResult> FindNotes(string id, string? q)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return NotFound();

            var page = await _noteService.GetPage(string.IsNullOrWhiteSpace(q) ? new NoteList(NoteListKind.Recent) : new NoteList(NoteListKind.Search, q), task.NoteIds);
            return PartialView("_FoundNotes", new TaskNotesViewModel(page.Notes, await _notebookWrapper.GetPathNames()));
        }

        [HttpPost("tasks/linknote")]
        public async Task<IActionResult> LinkNote(string id, string noteId)
        {
            var task = await _projectService.GetTask(id);
            if (task == null || await _noteService.GetNoteById(noteId, fromDB: true) is not { IsDeleted: false })
                return NotFound();

            if (!task.NoteIds.Contains(noteId))
            {
                task.NoteIds = [.. task.NoteIds, noteId];
                await _projectService.SaveTask(task);
                // It can have a line of this task, from an earlier link
                _ = await _linkedTasks.Update(task);
            }
            return PartialView("_TaskNotes", await GetNotes(task));
        }

        /// <summary>
        /// A line of this task in the note is an ordinary one from now on
        /// </summary>
        [HttpPost("tasks/unlinknote")]
        public async Task<IActionResult> UnlinkNote(string id, string noteId)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return NotFound();

            task.NoteIds = task.NoteIds.Where(x => x != noteId).ToList();
            await _projectService.SaveTask(task);
            return PartialView("_TaskNotes", await GetNotes(task));
        }

        /// <summary>
        /// Makes tasks of a note, or of some of its text
        /// </summary>
        /// <param name="titles">One for each line</param>
        /// <param name="dueOn">The dates of the lines, empty for none</param>
        [HttpPost("tasks/fromnote")]
        public async Task<IActionResult> AddTasksFromNote(string noteId, string? titles, string? projectId, TaskEffort effort, TaskPriority priority, bool isToDo, string?[]? dueOn)
        {
            if (await _noteService.GetNoteById(noteId, fromDB: true) is not { IsDeleted: false })
                return NotFound();

            var project = await _projectService.GetProject(projectId ?? "");
            var tasks = await _projectService.AddTasks(
                titles,
                new ProjectTask { ProjectId = project?.Id ?? "", Effort = effort, Priority = priority, IsToDo = isToDo, NoteIds = [noteId] },
                dueOn?.Select(NoteBody.ParseDueOn).ToList());

            return PartialView("_NoteTasks", new NoteTasksOfProjectsViewModel(noteId, tasks.Select(x => x.Id).ToList(), await _noteService.GetOpenTaskCountAsync()));
        }

        /// <param name="titles">One for each line</param>
        /// <param name="isInProject">Whether to go back to the page of the project</param>
        [HttpPost("tasks/add")]
        public async Task<IActionResult> AddTasks(string? titles, string? projectId, TaskEffort effort, TaskPriority priority, bool isToDo, bool isInProject)
        {
            var project = await _projectService.GetProject(projectId ?? "");
            _ = await _projectService.AddTasks(titles, new ProjectTask { ProjectId = project?.Id ?? "", Effort = effort, Priority = priority, IsToDo = isToDo });

            return Redirect((isInProject && project != null ? $"/projects/{project.Id}" : "/tasks") + "#add-tasks");
        }

        [HttpPost("tasks/save")]
        public async Task<IActionResult> SaveTask(string id, string? title, string? description, string? projectId, TaskEffort effort, TaskPriority priority,
            bool isToDo, bool isWaitingOn, bool isReward, string? dueOn, bool isDone)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return Redirect("/tasks");

            // The rows of tasks have one line
            title = Clean(title).ReplaceLineEndings(" ");
            if (title != "")
                task.Title = title;
            task.Description = Clean(description);
            task.ProjectId = (await _projectService.GetProject(projectId ?? ""))?.Id ?? "";
            task.Effort = effort;
            task.Priority = priority;
            task.IsToDo = isToDo;
            task.IsWaitingOn = isWaitingOn;
            task.IsReward = isReward;
            task.DueOn = NoteBody.ParseDueOn(dueOn);
            SetDone(task, isDone);
            await _projectService.SaveTask(task);
            _ = await _linkedTasks.Update(task);

            return Redirect(GetListPath(task));
        }

        [HttpPost("tasks/delete")]
        public async Task<IActionResult> DeleteTask(string id)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return Redirect("/tasks");

            await _projectService.DeleteTask(task);
            return Redirect(GetListPath(task));
        }

        private static string GetListPath(ProjectTask task) => string.IsNullOrEmpty(task.ProjectId) ? "/tasks" : $"/projects/{task.ProjectId}";

        // Doing it again keeps the first time
        private static void SetDone(ProjectTask task, bool isDone) => task.CompletedOnUtc = isDone ? task.CompletedOnUtc ?? DateTime.UtcNow : null;

        /// <param name="noteId">The note that is open in the browser, if any</param>
        [HttpPost("tasks/setdone")]
        public Task<IActionResult> SetDone(string id, bool isDone, string? noteId)
        {
            return Change(id, task => SetDone(task, isDone), noteId);
        }

        /// <param name="dueOn">Like 2026-12-31, or empty to remove the date</param>
        [HttpPost("tasks/setdue")]
        public async Task<IActionResult> SetDue(string id, string? dueOn)
        {
            var date = NoteBody.ParseDueOn(dueOn);
            return date == null && !string.IsNullOrEmpty(dueOn) ? BadRequest() : await Change(id, task => task.DueOn = date);
        }

        private async Task<IActionResult> Change(string id, Action<ProjectTask> change, string? noteId = null)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return NotFound();

            change(task);
            await _projectService.SaveTask(task);
            var noteVersion = await _linkedTasks.Update(task, noteId);

            var project = await _projectService.GetProject(task.ProjectId);
            var summary = project == null ? null : ProjectService.Summarize(project, await _projectService.GetTasks(project.Id));
            return Json(new { taskCount = await _noteService.GetOpenTaskCountAsync(), progress = summary?.Progress, percent = summary?.Percent, noteVersion });
        }
    }
}
