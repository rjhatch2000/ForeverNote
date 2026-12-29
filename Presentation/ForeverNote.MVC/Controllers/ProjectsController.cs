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
        private readonly TasksInAHatImportService _importService;
        private readonly RewardSetting _rewardSetting;
        private readonly TaskChangeService _taskChangeService;

        public ProjectsController(ProjectService projectService, INoteService noteService, NotebookWrapper notebookWrapper, LinkedTasks linkedTasks, TasksInAHatImportService importService, RewardSetting rewardSetting, TaskChangeService taskChangeService)
        {
            _projectService = projectService;
            _noteService = noteService;
            _notebookWrapper = notebookWrapper;
            _linkedTasks = linkedTasks;
            _importService = importService;
            _rewardSetting = rewardSetting;
            _taskChangeService = taskChangeService;
        }

        // Postgres text can't contain \0
        private static string Clean(string? text) => (text ?? "").Replace("\0", "").Trim();

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var tasks = (await _projectService.GetTasks()).ToLookup(x => x.ProjectId ?? "");
            var projects = await _projectService.GetProjects();
            var repeatCounts = await _projectService.GetRepeatCounts();
            return View(new ProjectsViewModel(
                projects.Select(x => ProjectService.Summarize(x, projects, tasks, repeatCounts)).ToList(),
                tasks[""].Count(x => x.CompletedOnUtc == null)));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Project(string id)
        {
            var project = await _projectService.GetProject(id);
            if (project == null)
                return RedirectToAction(nameof(Index));

            var projects = await _projectService.GetProjects();
            var tasks = (await _projectService.GetTasksIn(id)).ToLookup(x => x.ProjectId);
            var repeatCounts = await _projectService.GetRepeatCounts();
            return View(new ProjectViewModel(
                ProjectService.Summarize(project, projects, tasks, repeatCounts),
                (await _notebookWrapper.GetPathNames()).TryGetValue(project.NotebookId ?? "", out var name) ? name : null,
                tasks[id].ToList(),
                projects.Where(x => x.Id != id && x.IsPartOf(id)).Select(x => ProjectService.Summarize(x, projects, tasks, repeatCounts)).ToList()));
        }

        /// <param name="parentId">The project that it will be part of, if any</param>
        [HttpGet("new")]
        public async Task<IActionResult> New(string? parentId)
        {
            return View("Edit", await GetEditModel(new Project { ParentId = (await _projectService.GetProject(parentId ?? ""))?.Id ?? "" }, isNew: true));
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
            // Not itself or what is inside it, and a finished one only when it is chosen already
            var parents = (await _projectService.GetProjects())
                .Where(x => !x.IsPartOf(project.Id) && (x.PathStatus != ProjectStatus.Finished || x.Id == project.ParentId))
                .ToList();
            return new EditProjectViewModel(project, isNew, notebooks, parents);
        }

        /// <param name="id">Empty for a new project</param>
        /// <param name="parentId">The project that it is part of, or empty</param>
        [HttpPost("save")]
        public async Task<IActionResult> Save(string? id, string? name, string? description, ProjectStatus status, bool isOngoing, TaskPriority priority, bool isReward, string? notebookId, string? tags, string? parentId)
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
            var parent = await _projectService.GetProject(parentId ?? "");
            // It can't be inside itself: then it stays where it is
            if (parent?.IsPartOf(project.Id) != true)
                project.ParentId = parent?.Id ?? "";
            project.Tags = await _taskChangeService.ParseTags(tags, project.Id);
            await _projectService.SaveProject(project);

            return Redirect($"/projects/{project.Id}" + (isNew ? "#add-tasks" : ""));
        }

        [HttpPost("delete")]
        public async Task<IActionResult> Delete(string id)
        {
            var project = await _projectService.GetProject(id);
            if (project != null)
                await _projectService.DeleteProject(project);

            return project?.Parent == null ? RedirectToAction(nameof(Index)) : Redirect($"/projects/{project.ParentId}");
        }

        /// <summary>
        /// Remembers whether the menu shows the projects inside this one
        /// </summary>
        [HttpPost("setexpanded")]
        public async Task<IActionResult> SetExpanded(string id, bool isExpanded)
        {
            if (await _projectService.GetProject(id) == null)
                return NotFound();

            await _projectService.SetNavigationExpanded(id, isExpanded);
            return NoContent();
        }

        /// <summary>
        /// For the menu, after a task was changed
        /// </summary>
        [HttpGet("opencounts")]
        [ResponseCache(NoStore = true)]
        public async Task<IActionResult> OpenCounts() => Json(await _projectService.GetOpenCounts(await _projectService.GetProjects()));

        [HttpGet("tasks/{id}")]
        public async Task<IActionResult> Task(string id)
        {
            var task = await _projectService.GetTask(id);
            return task == null ? Redirect("/tasks") : View(new EditTaskViewModel(task, await _projectService.GetProjects(), await GetNotes(task), await _projectService.GetCompletions(id)));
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
        /// <param name="repeat">How often they come back, empty for once. Only with a date.</param>
        [HttpPost("tasks/fromnote")]
        public async Task<IActionResult> AddTasksFromNote(string noteId, string? titles, string? projectId, TaskEffort effort, TaskPriority priority, bool isToDo, string?[]? dueOn, string?[]? repeat)
        {
            if (await _noteService.GetNoteById(noteId, fromDB: true) is not { IsDeleted: false })
                return NotFound();

            var project = await _projectService.GetProject(projectId ?? "");
            var tasks = await _projectService.AddTasks(
                titles,
                new ProjectTask { ProjectId = project?.Id ?? "", Effort = effort, Priority = priority, IsToDo = isToDo, NoteIds = [noteId] },
                dueOn?.Select((x, i) => (NoteBody.ParseDueOn(x), repeat?.ElementAtOrDefault(i) is { } y && TaskRepeat.IsValid(y) ? y : null)).ToList());

            return PartialView("_NoteTasks", new NoteTasksOfProjectsViewModel(noteId, tasks.Select(x => x.Id).ToList(), await _noteService.GetOpenTaskCountAsync()));
        }

        [HttpGet("import")]
        public IActionResult Import() => View();

        /// <summary>
        /// Adds what is in an export of Tasks in a Hat
        /// </summary>
        /// <param name="isReplacing">Also changes what was imported before to what is in this file</param>
        /// <param name="isCheck">Only tells what it would do</param>
        [HttpPost("import")]
        [RequestSizeLimit(TasksInAHatImportService.MAX_MEGABYTES * 1024L * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = TasksInAHatImportService.MAX_MEGABYTES * 1024L * 1024)]
        public async Task<IActionResult> Import(IFormFile? file, bool isReplacing, bool isCheck, string? timeZone)
        {
            if (file == null)
                return BadRequest();

            try
            {
                await using var content = file.OpenReadStream();
                var result = await _importService.Import(content, isReplacing, isCheck, TaskRepeat.FindTimeZone(timeZone));
                // The lines of notes that became these tasks
                foreach (var task in result.ReplacedTasks.Where(x => x.NoteIds.Count > 0))
                    _ = await _linkedTasks.Update(task);
                return PartialView("_ImportResult", new TaskImportViewModel(result, isCheck));
            }
            catch (TaskImportException exception)
            {
                return PartialView("_ImportResult", new TaskImportViewModel(null, isCheck, exception.Message));
            }
        }

        /// <param name="titles">One for each line</param>
        /// <param name="isInProject">Whether to go back to the page of the project</param>
        /// <param name="isDaily">For every day</param>
        /// <param name="isReward">Treats</param>
        [HttpPost("tasks/add")]
        public async Task<IActionResult> AddTasks(string? titles, string? projectId, TaskEffort effort, TaskPriority priority, bool isToDo, bool isInProject, bool isDaily, bool isReward)
        {
            var project = await _projectService.GetProject(projectId ?? "");
            _ = await _projectService.AddTasks(titles, new ProjectTask
            {
                ProjectId = project?.Id ?? "", Effort = effort, Priority = priority, IsToDo = isToDo, IsReward = isReward, Repeat = isDaily ? TaskRepeat.EVERY_DAY : null
            });

            return Redirect((isInProject && project != null ? $"/projects/{project.Id}" : isDaily ? "/tasks/daily" : isReward ? "/tasks/rewards" : "/tasks") + "#add-tasks");
        }

        [HttpPost("tasks/save")]
        public async Task<IActionResult> SaveTask(string id, string? title, string? description, string? projectId, TaskEffort effort, TaskPriority priority,
            bool isToDo, bool isWaitingOn, bool isReward, string? dueOn, int repeatCount, string? repeatUnit, DayOfWeek[]? days, string? waitingFor,
            bool isDone, string? timeZone, string? tags, bool isDoing)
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
            task.StartedOnUtc = isDoing && !isDone ? task.StartedOnUtc ?? DateTime.UtcNow : null;
            task.Tags = await _taskChangeService.ParseTags(tags, task.Id);
            ProjectService.SetWaiting(task, isWaitingOn, Clean(waitingFor).ReplaceLineEndings(" "));
            task.IsReward = isReward;
            var date = NoteBody.ParseDueOn(dueOn);
            var repeat = TaskRepeat.Create(repeatCount, repeatUnit ?? "");
            if (repeatUnit == TaskRepeat.DAILY)
                (date, repeat) = (null, TaskRepeat.CreateDaily(days ?? []));
            // It can also have the day of the month that it is meant for
            if (date == task.DueOn && repeat != null && task.Repeat?.Split('-')[0] == repeat)
                repeat = task.Repeat;
            var isDateChanged = (date, repeat) != (task.DueOn, task.Repeat);
            (task.DueOn, task.Repeat) = (date, repeat);
            await _projectService.SetDone(task, isDone, TaskRepeat.FindTimeZone(timeZone));
            // What was chosen now wins from what it was before it was done
            if (!isDone && isDateChanged)
                (task.DueOn, task.Repeat) = (date, repeat);
            ProjectService.SetReady(task, TaskRepeat.FindTimeZone(timeZone));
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

        private static string GetListPath(ProjectTask task) => string.IsNullOrEmpty(task.ProjectId) ? TaskRepeat.IsDaily(task.Repeat) ? "/tasks/daily" : "/tasks" : $"/projects/{task.ProjectId}";

        /// <param name="noteId">The note that is open in the browser, if any</param>
        [HttpPost("tasks/setdone")]
        public Task<IActionResult> SetDone(string id, bool isDone, string? noteId, string? timeZone)
        {
            return Change(id, task => _projectService.SetDone(task, isDone, TaskRepeat.FindTimeZone(timeZone)), noteId, isDone);
        }

        /// <param name="dueOn">Like 2026-12-31, or empty to remove the date</param>
        [HttpPost("tasks/setdue")]
        public async Task<IActionResult> SetDue(string id, string? dueOn, string? timeZone)
        {
            var date = NoteBody.ParseDueOn(dueOn);
            if (date == null && !string.IsNullOrEmpty(dueOn))
                return BadRequest();

            return await Change(id, task =>
            {
                // It has days instead
                if (TaskRepeat.IsDaily(task.Repeat))
                    return System.Threading.Tasks.Task.CompletedTask;

                // Another date is also another day of the month
                (task.DueOn, task.Repeat) = (date, task.Repeat?.Split('-')[0]);
                ProjectService.SetReady(task, TaskRepeat.FindTimeZone(timeZone));
                return System.Threading.Tasks.Task.CompletedTask;
            });
        }

        /// <param name="otherId">The daily task whose place it gets</param>
        [HttpPost("tasks/movedaily")]
        public async Task<IActionResult> MoveDaily(string id, string otherId)
        {
            return await _projectService.MoveDailyTask(id, otherId) ? Ok() : NotFound();
        }

        /// <summary>
        /// What it waited on is there, so it can be done
        /// </summary>
        [HttpPost("tasks/stopwaiting")]
        public Task<IActionResult> StopWaiting(string id)
        {
            return Change(id, task =>
            {
                ProjectService.SetWaiting(task, false);
                return System.Threading.Tasks.Task.CompletedTask;
            });
        }

        private async Task<IActionResult> Change(string id, Func<ProjectTask, Task> change, string? noteId = null, bool isJustDone = false)
        {
            var task = await _projectService.GetTask(id);
            if (task == null)
                return NotFound();

            await change(task);
            await _projectService.SaveTask(task);
            var noteVersion = await _linkedTasks.Update(task, noteId);

            var project = await _projectService.GetProject(task.ProjectId);
            var summary = project == null ? null : ProjectService.Summarize(
                project, await _projectService.GetProjects(), (await _projectService.GetTasksIn(project.Id)).ToLookup(x => x.ProjectId), await _projectService.GetRepeatCounts());
            return Json(new
            {
                taskCount = await _noteService.GetOpenTaskCountAsync(),
                progress = summary?.Progress,
                percent = summary?.Percent,
                noteVersion,
                hasEarnedReward = isJustDone && await _rewardSetting.IsEarnedBy(task, project),
            });
        }
    }
}
