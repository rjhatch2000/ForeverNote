using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// Projects and their tasks. A task doesn't need a project.
    /// </summary>
    public class ProjectService
    {
        private readonly IRepository<Project> _projectRepository;
        private readonly IRepository<ProjectTask> _taskRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;

        public ProjectService(IRepository<Project> projectRepository, IRepository<ProjectTask> taskRepository, IRepository<TaskCompletion> completionRepository)
        {
            _projectRepository = projectRepository;
            _taskRepository = taskRepository;
            _completionRepository = completionRepository;
        }

        /// <summary>
        /// The order of priorities. Without one, it comes before the ones that were put off.
        /// </summary>
        public static int Rank(TaskPriority priority)
        {
            return priority == TaskPriority.None ? 9 : (int)priority * 2;
        }

        /// <summary>
        /// A task without a priority has the one of its project, or of the project around that one
        /// </summary>
        /// <param name="project">Null when it has none</param>
        public static TaskPriority GetPriority(ProjectTask task, Project project)
        {
            return task.Priority == TaskPriority.None ? project?.PathPriority ?? TaskPriority.None : task.Priority;
        }

        #region Projects

        /// <summary>
        /// The most important ones first. Every project is followed by the ones inside it.
        /// </summary>
        public async Task<IList<Project>> GetProjects()
        {
            return ProjectTree.Flatten((await GetAllProjects())
                .Where(x => !x.IsInTrash)
                .OrderBy(x => x.Status)
                .ThenBy(x => Rank(x.PathPriority))
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase));
        }

        // Also the ones in the trash
        private async Task<IList<Project>> GetAllProjects()
        {
            var projects = await _projectRepository.Table.ToListAsync();
            ProjectTree.Link(projects);
            return projects;
        }

        /// <returns>Null when there is none, or when it is in the trash</returns>
        public async Task<Project> GetProject(string id)
        {
            return (await GetAllProjects()).FirstOrDefault(x => x.Id == id && !x.IsInTrash);
        }

        public async Task<int> GetActiveProjectCount()
        {
            return (await GetAllProjects()).Count(x => !x.IsInTrash && x.IsActive);
        }

        /// <summary>
        /// How many tasks aren't done in each project and the ones inside it, by its id
        /// </summary>
        /// <param name="projects">All projects</param>
        public async Task<IDictionary<string, int>> GetOpenCounts(IList<Project> projects)
        {
            var counts = await (await QueryTasks())
                .Where(x => x.CompletedOnUtc == null && x.ProjectId != null)
                .GroupBy(x => x.ProjectId)
                .Select(x => new { x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
            return projects.ToDictionary(x => x.Id, x => projects.Where(y => y.IsPartOf(x.Id)).Sum(y => counts.GetValueOrDefault(y.Id)));
        }

        /// <summary>
        /// Remembers whether the menu shows the projects inside this one
        /// </summary>
        public async Task SetNavigationExpanded(string id, bool isExpanded)
        {
            await _projectRepository.UpdateField(id, x => x.NavigationExpanded, isExpanded);
        }

        private static DateTime Lately => DateTime.UtcNow.AddDays(-30);

        /// <summary>
        /// How many times the repeating tasks were done in the last 30 days, by their id
        /// </summary>
        public async Task<IDictionary<string, int>> GetRepeatCounts()
        {
            var lately = Lately;
            return await _completionRepository.Table
                .Where(x => x.DoneOnUtc > lately)
                .GroupBy(x => x.TaskId)
                .Select(x => new { x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
        }

        /// <summary>
        /// How far a project is, together with the ones inside it
        /// </summary>
        /// <param name="projects">All projects, or at least the ones inside it</param>
        /// <param name="tasks">By the id of their project, at least those of these projects</param>
        /// <param name="repeatCounts">See <see cref="GetRepeatCounts"/></param>
        public static ProjectSummary Summarize(Project project, IEnumerable<Project> projects, ILookup<string, ProjectTask> tasks, IDictionary<string, int> repeatCounts)
        {
            var lately = Lately;
            var inside = projects.Where(x => x.Id != project.Id && x.IsPartOf(project.Id)).ToList();
            var list = inside.Prepend(project).SelectMany(x => tasks[x.Id]).ToList();
            var inactiveIds = inside.Where(x => !x.IsActiveIn(project.Id)).Select(x => x.Id).ToHashSet();
            return new ProjectSummary(
                project,
                list.Count(x => x.CompletedOnUtc == null),
                list.Count(x => x.CompletedOnUtc != null),
                list.Sum(x => repeatCounts.TryGetValue(x.Id, out var count) ? count : x.CompletedOnUtc > lately ? 1 : 0),
                Sort(list.Where(x => x.CompletedOnUtc == null && !x.IsWaitingOn && !TaskRepeat.IsDaily(x.Repeat) && !inactiveIds.Contains(x.ProjectId))).FirstOrDefault());
        }

        public async Task SaveProject(Project project)
        {
            project.UpdatedOnUtc = DateTime.UtcNow;
            _ = await _projectRepository.Table.AnyAsync(x => x.Id == project.Id)
                ? await _projectRepository.UpdateAsync(project)
                : await _projectRepository.InsertAsync(project);
        }

        #endregion

        #region Tasks

        /// <summary>
        /// The most important ones first, then the ones that are due first, then the oldest
        /// </summary>
        public static IEnumerable<ProjectTask> Sort(IEnumerable<ProjectTask> tasks)
        {
            return tasks
                .OrderBy(x => Rank(x.Priority))
                .ThenBy(x => x.DueOn ?? DateOnly.MaxValue)
                .ThenBy(x => x.CreatedOnUtc)
                .ThenBy(x => x.Id);
        }

        // Not the ones that are in the trash, by themselves or with a project
        private Task<IQueryable<ProjectTask>> QueryTasks() => QueryTasks(x => x.IsInTrash);

        /// <summary>
        /// Not those of projects that are on hold or finished
        /// </summary>
        private Task<IQueryable<ProjectTask>> QueryActiveTasks() => QueryTasks(x => x.IsInTrash || !x.IsActive);

        private async Task<IQueryable<ProjectTask>> QueryTasks(Func<Project, bool> isHidden)
        {
            var hiddenIds = (await GetAllProjects()).Where(isHidden).Select(x => x.Id).ToList();
            return _taskRepository.Table.Where(x => !x.IsDeleted && (x.ProjectId == null || !hiddenIds.Contains(x.ProjectId)));
        }

        /// <summary>
        /// The ones to do now. The daily ones have their own list.
        /// </summary>
        private async Task<IQueryable<ProjectTask>> QueryOpenTasks() => (await QueryActiveTasks())
            .Where(x => x.CompletedOnUtc == null && (x.Repeat == null || !x.Repeat.StartsWith(TaskRepeat.DAILY)));

        /// <summary>
        /// All tasks, also the ones that are done
        /// </summary>
        public async Task<IList<ProjectTask>> GetTasks()
        {
            return Sort(await (await QueryTasks()).ToListAsync()).ToList();
        }

        /// <summary>
        /// The tasks of a project and of the ones inside it, also the ones that are done
        /// </summary>
        public async Task<IList<ProjectTask>> GetTasksIn(string projectId)
        {
            var ids = (await GetAllProjects()).Where(x => !x.IsInTrash && x.IsPartOf(projectId)).Select(x => x.Id).ToList();
            return Sort(await _taskRepository.Table.Where(x => !x.IsDeleted && ids.Contains(x.ProjectId)).ToListAsync()).ToList();
        }

        public async Task<IList<ProjectTask>> GetTasksById(IEnumerable<string> ids)
        {
            return await (await QueryTasks()).Where(x => ids.Contains(x.Id)).ToListAsync();
        }

        /// <param name="lastDueOn">Only the ones that are due by then</param>
        public async Task<IList<ProjectTask>> GetOpenTasks(DateOnly? lastDueOn = null)
        {
            return Sort(await (await QueryOpenTasks()).Where(x => lastDueOn == null || x.DueOn <= lastDueOn).ToListAsync()).ToList();
        }

        /// <summary>
        /// The daily tasks for all days of the week, also the ones that are done
        /// </summary>
        public async Task<IList<ProjectTask>> GetDailyTasks()
        {
            return Sort(await (await QueryActiveTasks()).Where(x => x.Repeat.StartsWith(TaskRepeat.DAILY)).ToListAsync())
                .OrderBy(x => x.DailyOrder == 0 ? int.MaxValue : x.DailyOrder)
                .ToList();
        }

        /// <summary>
        /// Puts a daily task in the place of another one, which moves up or down for it
        /// </summary>
        /// <returns>False when one of them isn't in the list</returns>
        public async Task<bool> MoveDailyTask(string id, string otherId)
        {
            var tasks = (await GetDailyTasks()).ToList();
            var (from, to) = (tasks.FindIndex(x => x.Id == id), tasks.FindIndex(x => x.Id == otherId));
            if (from < 0 || to < 0)
                return false;

            var task = tasks[from];
            tasks.RemoveAt(from);
            tasks.Insert(to, task);
            for (var i = 0; i < tasks.Count; i++)
            {
                if (tasks[i].DailyOrder != i + 1)
                    await _taskRepository.UpdateField(tasks[i].Id, x => x.DailyOrder, i + 1);
            }
            return true;
        }

        /// <summary>
        /// The ones that wait on someone or something: first the ones with a due date, then the ones that wait the longest
        /// </summary>
        public async Task<IList<ProjectTask>> GetWaitingTasks()
        {
            return await (await QueryActiveTasks())
                .Where(x => x.IsWaitingOn && x.CompletedOnUtc == null)
                .OrderBy(x => x.DueOn ?? DateOnly.MaxValue)
                .ThenBy(x => x.WaitingSinceUtc)
                .ThenBy(x => x.CreatedOnUtc)
                .ToListAsync();
        }

        /// <summary>
        /// Changes the task without saving it
        /// </summary>
        public static void SetWaiting(ProjectTask task, bool isWaitingOn, string waitingFor = null)
        {
            task.WaitingSinceUtc = !isWaitingOn ? null : task.IsWaitingOn ? task.WaitingSinceUtc : DateTime.UtcNow;
            task.WaitingFor = isWaitingOn && !string.IsNullOrEmpty(waitingFor) ? waitingFor : null;
            task.IsWaitingOn = isWaitingOn;
        }

        public async Task<int> GetOpenTaskCount()
        {
            return await (await QueryOpenTasks()).CountAsync();
        }

        /// <returns>Null when there is none, or when it or its project is in the trash</returns>
        public async Task<ProjectTask> GetTask(string id)
        {
            return await (await QueryTasks()).FirstOrDefaultAsync(x => x.Id == id);
        }

        /// <summary>
        /// Adds a task for every line that isn't empty
        /// </summary>
        /// <param name="example">What they have in common</param>
        /// <param name="dates">Of the lines, if they have one</param>
        public async Task<IList<ProjectTask>> AddTasks(string lines, ProjectTask example, IList<(DateOnly? DueOn, string Repeat)> dates = null)
        {
            var now = DateTime.UtcNow;
            var tasks = (lines ?? "").Replace("\0", "")
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((title, i) => new ProjectTask
                {
                    ProjectId = example.ProjectId,
                    Title = title,
                    Description = example.Description ?? "",
                    Effort = example.Effort,
                    Priority = example.Priority,
                    IsToDo = example.IsToDo,
                    IsReward = example.IsReward,
                    StartedOnUtc = example.StartedOnUtc,
                    IsWaitingOn = example.IsWaitingOn,
                    WaitingFor = example.WaitingFor,
                    WaitingSinceUtc = example.WaitingSinceUtc,
                    Tags = [.. example.Tags],
                    DueOn = dates?.ElementAtOrDefault(i).DueOn,
                    Repeat = dates == null ? example.Repeat : dates.ElementAtOrDefault(i).Repeat,
                    NoteIds = [.. example.NoteIds],
                    // They stay in this order
                    CreatedOnUtc = now.AddMilliseconds(i),
                    UpdatedOnUtc = now,
                })
                .ToList();
            if (tasks.Count > 0)
                await _taskRepository.InsertManyAsync(tasks);
            return tasks;
        }

        /// <summary>
        /// The tasks that are linked to a note, also the ones that are done
        /// </summary>
        public async Task<IList<ProjectTask>> GetTasksOfNote(string noteId)
        {
            return Sort(await (await QueryTasks()).Where(x => x.NoteIds.Contains(noteId)).ToListAsync()).OrderBy(x => x.CompletedOnUtc != null).ToList();
        }

        /// <summary>
        /// Which notes and tasks are linked. A line of a checklist that names such a task isn't something to do by itself.
        /// </summary>
        public async Task<HashSet<(string NoteId, string TaskId)>> GetNoteLinks()
        {
            var tasks = await (await QueryTasks()).Where(x => x.NoteIds.Count > 0).Select(x => new { x.Id, x.NoteIds }).ToListAsync();
            return tasks.SelectMany(x => x.NoteIds.Select(noteId => (noteId, x.Id))).ToHashSet();
        }

        public async Task SaveTask(ProjectTask task)
        {
            task.UpdatedOnUtc = DateTime.UtcNow;
            _ = await _taskRepository.UpdateAsync(task);
        }

        #endregion

        #region Tags

        /// <summary>
        /// The tags of projects and tasks
        /// </summary>
        /// <param name="ignoreId">A project or task whose tags don't count</param>
        public async Task<IList<string>> GetTagsInUse(string ignoreId = null)
        {
            var tags = (await GetAllProjects()).Where(x => !x.IsInTrash && x.Id != ignoreId).Select(x => x.Tags).ToList();
            tags.AddRange(await (await QueryTasks()).Where(x => x.Id != ignoreId && x.Tags.Count > 0).Select(x => x.Tags).ToListAsync());
            return tags.SelectMany(x => x).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        #endregion

        #region Done

        /// <summary>
        /// Changes the task without saving it. Doing it again keeps the first time.
        /// </summary>
        /// <param name="timeZone">Where the browser is</param>
        public async Task SetDone(ProjectTask task, bool isDone, TimeZoneInfo timeZone)
        {
            if (isDone == (task.CompletedOnUtc != null))
                return;

            if (isDone)
            {
                task.CompletedOnUtc = DateTime.UtcNow;
                task.StartedOnUtc = null;
                if (task.Repeat != null)
                {
                    _ = await _completionRepository.InsertAsync(new TaskCompletion { TaskId = task.Id, DoneOnUtc = task.CompletedOnUtc.Value, DueOn = task.DueOn, Repeat = task.Repeat });
                    if (task.DueOn != null)
                        (task.DueOn, task.Repeat) = TaskRepeat.GetNext(task.DueOn.Value, task.Repeat, TaskRepeat.GetDay(task.CompletedOnUtc.Value, timeZone));
                }
            }
            else
            {
                var completion = await _completionRepository.Table.FirstOrDefaultAsync(x => x.TaskId == task.Id && x.DoneOnUtc == task.CompletedOnUtc);
                if (completion != null)
                {
                    // Unless another date or repeat was chosen in the meantime
                    if (completion.DueOn != null &&
                        (task.DueOn, task.Repeat) == TaskRepeat.GetNext(completion.DueOn.Value, completion.Repeat, TaskRepeat.GetDay(completion.DoneOnUtc, timeZone)))
                    {
                        task.DueOn = completion.DueOn;
                        task.Repeat = completion.Repeat;
                    }
                    _ = await _completionRepository.DeleteAsync(completion);
                }
                task.CompletedOnUtc = null;
            }
            SetReady(task, timeZone);
        }

        /// <summary>
        /// After its date or its repeat was changed: when it has to be done again
        /// </summary>
        public static void SetReady(ProjectTask task, TimeZoneInfo timeZone)
        {
            task.ReadyOnUtc = task.CompletedOnUtc == null || task.Repeat == null ? null
                : task.DueOn != null ? TaskRepeat.GetStart(task.DueOn.Value, timeZone)
                : TaskRepeat.GetReady(task.CompletedOnUtc.Value, task.Repeat, timeZone);
        }

        /// <summary>
        /// The tasks that were done since then, and how many times. The last ones first.
        /// </summary>
        public async Task<IList<(ProjectTask Task, int Count)>> GetDoneTasks(DateTime since)
        {
            // Of a repeating task, the last time is in both
            var times = (await _completionRepository.Table.Where(x => x.DoneOnUtc >= since).Select(x => new { x.TaskId, x.DoneOnUtc }).ToListAsync())
                .Select(x => (x.TaskId, x.DoneOnUtc))
                .ToHashSet();
            var ids = times.Select(x => x.TaskId).Distinct().ToList();
            var tasks = await (await QueryTasks()).Where(x => x.CompletedOnUtc >= since || ids.Contains(x.Id)).ToListAsync();
            times.UnionWith(tasks.Where(x => x.CompletedOnUtc >= since).Select(x => (x.Id, x.CompletedOnUtc.Value)));

            var timesById = times.ToLookup(x => x.TaskId, x => x.DoneOnUtc);
            return tasks.OrderByDescending(x => timesById[x.Id].Max()).Select(x => (x, timesById[x.Id].Count())).ToList();
        }

        /// <summary>
        /// Opens the repeating tasks again that have rested long enough
        /// </summary>
        /// <returns>Those tasks</returns>
        public async Task<IList<ProjectTask>> WakeTasks()
        {
            var now = DateTime.UtcNow;
            var tasks = await _taskRepository.Table.Where(x => x.ReadyOnUtc <= now).ToListAsync();
            if (tasks.Count > 0)
            {
                // Only these fields, and only when nobody changed them in the meantime
                await _taskRepository.UpdateManyAsync(
                    x => x.ReadyOnUtc <= now,
                    UpdateBuilder<ProjectTask>.Create().Set(x => x.CompletedOnUtc, null).Set(x => x.ReadyOnUtc, null));
            }
            return tasks;
        }

        /// <summary>
        /// The times that a repeating task was done, the last ones first
        /// </summary>
        public async Task<IList<TaskCompletion>> GetCompletions(string taskId)
        {
            return await _completionRepository.Table.Where(x => x.TaskId == taskId).OrderByDescending(x => x.DoneOnUtc).ToListAsync();
        }

        #endregion

        #region Search

        public async Task<IList<Project>> SearchProjects(IList<string> terms)
        {
            if (terms.Count == 0)
                return [];

            return (await GetProjects()).Where(x => Contains(terms, x.Name, x.Description)).ToList();
        }

        /// <summary>
        /// The ones that aren't done come first
        /// </summary>
        public async Task<IList<ProjectTask>> SearchTasks(IList<string> terms)
        {
            if (terms.Count == 0)
                return [];

            return (await GetTasks())
                .Where(x => Contains(terms, x.Title, x.Description))
                .OrderBy(x => x.CompletedOnUtc != null)
                .ToList();
        }

        private static bool Contains(IList<string> terms, string title, string description)
        {
            return terms.All(term =>
                title?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
                description?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
        }

        #endregion

        #region Trash

        /// <summary>
        /// The ones that were deleted by themselves, not those inside them
        /// </summary>
        public async Task<IList<Project>> GetDeletedProjects()
        {
            return await _projectRepository.Table.Where(x => x.IsDeleted).OrderByDescending(x => x.UpdatedOnUtc).ToListAsync();
        }

        /// <summary>
        /// The ones that were deleted by themselves
        /// </summary>
        public async Task<IList<ProjectTask>> GetDeletedTasks()
        {
            return await _taskRepository.Table.Where(x => x.IsDeleted).OrderByDescending(x => x.UpdatedOnUtc).ToListAsync();
        }

        public async Task<int> GetDeletedCount()
        {
            return await _projectRepository.Table.CountAsync(x => x.IsDeleted) + await _taskRepository.Table.CountAsync(x => x.IsDeleted);
        }

        public async Task DeleteProject(Project project)
        {
            project.IsDeleted = true;
            await SaveProject(project);
        }

        public async Task DeleteTask(ProjectTask task)
        {
            task.IsDeleted = true;
            await SaveTask(task);
        }

        /// <returns>Null when it isn't in the trash</returns>
        public async Task<Project> RestoreProject(string id)
        {
            var project = (await GetAllProjects()).FirstOrDefault(x => x.Id == id && x.IsDeleted);
            if (project != null)
            {
                project.IsDeleted = false;
                // It would still be out of sight
                if (project.Parent == null || project.Parent.IsInTrash)
                    (project.ParentId, project.Parent) = ("", null);
                await SaveProject(project);
            }
            return project;
        }

        /// <returns>Null when it isn't in the trash</returns>
        public async Task<ProjectTask> RestoreTask(string id)
        {
            var task = await _taskRepository.Table.FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted);
            if (task != null)
            {
                task.IsDeleted = false;
                // It would still be out of sight
                if (await GetProject(task.ProjectId) == null)
                    task.ProjectId = "";
                await SaveTask(task);
            }
            return task;
        }

        /// <summary>
        /// Only what is in the trash, with the projects inside it
        /// </summary>
        public async Task DeleteProjectForever(string id)
        {
            // The projects and tasks that were deleted before it have their own place in the trash
            var ids = (await GetAllProjects()).Where(x => x.GetPath().LastOrDefault(y => y.IsDeleted)?.Id == id).Select(x => x.Id).ToList();
            if (ids.Count == 0)
                return;

            await DeleteTasks(x => ids.Contains(x.ProjectId) && !x.IsDeleted);
            await _projectRepository.DeleteManyAsync(x => ids.Contains(x.Id));
        }

        /// <summary>
        /// Only what is in the trash
        /// </summary>
        public async Task DeleteTaskForever(string id)
        {
            await DeleteTasks(x => x.Id == id && x.IsDeleted);
        }

        private async Task DeleteTasks(Expression<Func<ProjectTask, bool>> filter)
        {
            var ids = await _taskRepository.Table.Where(filter).Select(x => x.Id).ToListAsync();
            await _completionRepository.DeleteManyAsync(x => ids.Contains(x.TaskId));
            await _taskRepository.DeleteManyAsync(x => ids.Contains(x.Id));
        }

        /// <summary>
        /// Only what went to the trash before that moment. A project goes with everything in it that wasn't deleted by itself.
        /// </summary>
        public async Task DeleteTrashFromBefore(DateTime utc)
        {
            var projectIds = (await GetAllProjects()).Where(x => x.GetPath().LastOrDefault(y => y.IsDeleted)?.DeletedOnUtc < utc).Select(x => x.Id).ToList();
            await DeleteTasks(x => x.IsDeleted ? x.DeletedOnUtc < utc : projectIds.Contains(x.ProjectId));
            await _projectRepository.DeleteManyAsync(x => projectIds.Contains(x.Id));
        }

        public async Task EmptyTrash()
        {
            foreach (var project in await GetDeletedProjects())
                await DeleteProjectForever(project.Id);
            await DeleteTasks(x => x.IsDeleted);
        }

        #endregion
    }
}
