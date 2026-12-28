using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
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

        public ProjectService(IRepository<Project> projectRepository, IRepository<ProjectTask> taskRepository)
        {
            _projectRepository = projectRepository;
            _taskRepository = taskRepository;
        }

        /// <summary>
        /// The order of priorities. Without one, it comes before the ones that were put off.
        /// </summary>
        private static int Rank(TaskPriority priority)
        {
            return priority == TaskPriority.None ? 9 : (int)priority * 2;
        }

        #region Projects

        /// <summary>
        /// The most important ones first
        /// </summary>
        public async Task<IList<Project>> GetProjects()
        {
            return (await _projectRepository.Table.Where(x => !x.IsDeleted).ToListAsync())
                .OrderBy(x => x.Status)
                .ThenBy(x => Rank(x.Priority))
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <returns>Null when there is none, or when it is in the trash</returns>
        public async Task<Project> GetProject(string id)
        {
            return await _projectRepository.Table.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        }

        public async Task<int> GetActiveProjectCount()
        {
            return await _projectRepository.Table.CountAsync(x => !x.IsDeleted && x.Status == ProjectStatus.Active);
        }

        /// <param name="tasks">All of its tasks</param>
        public static ProjectSummary Summarize(Project project, IEnumerable<ProjectTask> tasks)
        {
            var lately = DateTime.UtcNow.AddDays(-30);
            var list = tasks.ToList();
            return new ProjectSummary(
                project,
                list.Count(x => x.CompletedOnUtc == null),
                list.Count(x => x.CompletedOnUtc != null),
                list.Count(x => x.CompletedOnUtc > lately),
                Sort(list.Where(x => x.CompletedOnUtc == null && !x.IsWaitingOn)).FirstOrDefault());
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

        private IQueryable<ProjectTask> Tasks => _taskRepository.Table
            .Where(x => !x.IsDeleted && !_projectRepository.Table.Any(p => p.Id == x.ProjectId && p.IsDeleted));

        /// <summary>
        /// The ones to do now: not those of projects that are on hold or finished
        /// </summary>
        private IQueryable<ProjectTask> OpenTasks => Tasks
            .Where(x => x.CompletedOnUtc == null && !_projectRepository.Table.Any(p => p.Id == x.ProjectId && p.Status != ProjectStatus.Active));

        /// <summary>
        /// All tasks, also the ones that are done
        /// </summary>
        /// <param name="projectId">Null for those of every project, and without a project</param>
        public async Task<IList<ProjectTask>> GetTasks(string projectId = null)
        {
            return Sort(await Tasks.Where(x => projectId == null || x.ProjectId == projectId).ToListAsync()).ToList();
        }

        /// <param name="lastDueOn">Only the ones that are due by then</param>
        public async Task<IList<ProjectTask>> GetOpenTasks(DateOnly? lastDueOn = null)
        {
            return Sort(await OpenTasks.Where(x => lastDueOn == null || x.DueOn <= lastDueOn).ToListAsync()).ToList();
        }

        public async Task<int> GetOpenTaskCount()
        {
            return await OpenTasks.CountAsync();
        }

        /// <returns>Null when there is none, or when it or its project is in the trash</returns>
        public async Task<ProjectTask> GetTask(string id)
        {
            return await Tasks.FirstOrDefaultAsync(x => x.Id == id);
        }

        /// <summary>
        /// Adds a task for every line that isn't empty
        /// </summary>
        /// <param name="example">What they have in common</param>
        /// <param name="dueOn">The dates of the lines, if they have one</param>
        public async Task<IList<ProjectTask>> AddTasks(string lines, ProjectTask example, IList<DateOnly?> dueOn = null)
        {
            var now = DateTime.UtcNow;
            var tasks = (lines ?? "").Replace("\0", "")
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((title, i) => new ProjectTask
                {
                    ProjectId = example.ProjectId,
                    Title = title,
                    Description = "",
                    Effort = example.Effort,
                    Priority = example.Priority,
                    IsToDo = example.IsToDo,
                    DueOn = dueOn?.ElementAtOrDefault(i),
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
            return Sort(await Tasks.Where(x => x.NoteIds.Contains(noteId)).ToListAsync()).OrderBy(x => x.CompletedOnUtc != null).ToList();
        }

        /// <summary>
        /// Which notes and tasks are linked. A line of a checklist that names such a task isn't something to do by itself.
        /// </summary>
        public async Task<HashSet<(string NoteId, string TaskId)>> GetNoteLinks()
        {
            var tasks = await Tasks.Where(x => x.NoteIds.Count > 0).Select(x => new { x.Id, x.NoteIds }).ToListAsync();
            return tasks.SelectMany(x => x.NoteIds.Select(noteId => (noteId, x.Id))).ToHashSet();
        }

        public async Task SaveTask(ProjectTask task)
        {
            task.UpdatedOnUtc = DateTime.UtcNow;
            _ = await _taskRepository.UpdateAsync(task);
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
            var project = await _projectRepository.Table.FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted);
            if (project != null)
            {
                project.IsDeleted = false;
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
        /// Only what is in the trash
        /// </summary>
        public async Task DeleteProjectForever(string id)
        {
            if (!await _projectRepository.Table.AnyAsync(x => x.Id == id && x.IsDeleted))
                return;

            // The tasks that were deleted before it have their own place in the trash
            await _taskRepository.DeleteManyAsync(x => x.ProjectId == id && !x.IsDeleted);
            await _projectRepository.DeleteManyAsync(x => x.Id == id);
        }

        /// <summary>
        /// Only what is in the trash
        /// </summary>
        public async Task DeleteTaskForever(string id)
        {
            await _taskRepository.DeleteManyAsync(x => x.Id == id && x.IsDeleted);
        }

        public async Task EmptyTrash()
        {
            foreach (var project in await GetDeletedProjects())
                await DeleteProjectForever(project.Id);
            await _taskRepository.DeleteManyAsync(x => x.IsDeleted);
        }

        #endregion
    }
}
