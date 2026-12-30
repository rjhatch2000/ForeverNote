using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Notes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Projects
{
    public enum TaskField
    {
        Title,
        Project,
        Priority,
        Effort,
        Due,
        Repeat,
        ToDo,
        Waiting,
        Reward,
        Done,
        Deleted,
        /// <summary>All of them, separated by commas</summary>
        Tags,
        AddTags,
        RemoveTags,
        /// <summary>Its column on the board, see <see cref="TaskStage"/></summary>
        Stage,
        /// <summary>Changes nothing, but the task was looked at, so it isn't old anymore</summary>
        Reviewed,
    }

    /// <param name="Tasks">The ones that were changed</param>
    /// <param name="SkippedCount">Daily tasks, which can't have a due date</param>
    /// <param name="UndoId">See <see cref="TaskChangeService.Undo"/></param>
    public record TaskChangeResult(IList<ProjectTask> Tasks, int SkippedCount, string UndoId);

    /// <summary>
    /// Changes one field of many tasks at once, and can undo that
    /// </summary>
    public class TaskChangeService
    {
        private static readonly TimeSpan _undoTime = TimeSpan.FromHours(1);

        private readonly IRepository<ProjectTask> _taskRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;
        private readonly ProjectService _projectService;
        private readonly INoteService _noteService;
        private readonly IMemoryCache _cache;
        private readonly ICurrentUser _currentUser;

        public TaskChangeService(IRepository<ProjectTask> taskRepository, IRepository<TaskCompletion> completionRepository, ProjectService projectService, INoteService noteService, IMemoryCache cache, ICurrentUser currentUser)
        {
            _taskRepository = taskRepository;
            _completionRepository = completionRepository;
            _projectService = projectService;
            _noteService = noteService;
            _cache = cache;
            _currentUser = currentUser;
        }

        /// <summary>
        /// Tags for projects and tasks. The ones that are in use, also on notes, are written the same way.
        /// </summary>
        /// <param name="tags">Separated by commas</param>
        /// <param name="ignoreId">The project or task that gets them, so that it can write its own tag in another way</param>
        public async Task<IList<string>> ParseTags(string tags, string ignoreId = null)
        {
            return string.IsNullOrWhiteSpace(tags) ? [] : TagText.Parse(tags, (await _projectService.GetTagsInUse(ignoreId)).Concat((await _noteService.GetTagsInUse()).Select(x => x.Name)));
        }

        /// <summary>What the tasks were before a change</summary>
        private record Before(TaskField Field, IList<ProjectTask> Tasks, IList<TaskCompletion> Completions);

        /// <param name="value">
        /// The id of a project or empty for none, the name of a priority, effort or stage, a date like 2026-12-31 or empty, true or false, or for
        /// <see cref="TaskField.Repeat"/> see <see cref="TaskRepeat"/>, empty for once, or only "on" for a daily task that keeps its days if it has them
        /// </param>
        /// <param name="timeZone">Where the browser is</param>
        /// <returns>Null when the value isn't valid</returns>
        public async Task<TaskChangeResult> Change(IList<string> ids, TaskField field, string value, TimeZoneInfo timeZone)
        {
            var change = await GetChange(field, value ?? "", timeZone, ids.Count == 1 ? ids[0] : null);
            if (change == null)
                return null;

            var tasks = await GetTasks(ids);
            var skippedCount = 0;
            if (field == TaskField.Due)
            {
                skippedCount = tasks.Count;
                tasks = tasks.Where(x => !TaskRepeat.IsDaily(x.Repeat)).ToList();
                skippedCount -= tasks.Count;
            }

            // These are other objects than the ones that are changed
            var taskIds = tasks.Select(x => x.Id).ToList();
            var before = new Before(field, await GetTasks(taskIds), field is TaskField.Done or TaskField.Stage ? await GetCompletions(taskIds) : []);

            foreach (var task in tasks)
            {
                await change(task);
                task.UpdatedOnUtc = DateTime.UtcNow;
            }
            _ = await _taskRepository.UpdateAsync(tasks);

            var undoId = Guid.NewGuid().ToString("N");
            _ = _cache.Set(GetKey(undoId), before, _undoTime);
            return new TaskChangeResult(tasks, skippedCount, undoId);
        }

        /// <summary>
        /// Gives the field back what it was in all tasks of a change. Other changes since then stay.
        /// </summary>
        /// <returns>Null when it is too long ago</returns>
        public async Task<TaskChangeResult> Undo(string undoId)
        {
            if (!_cache.TryGetValue(GetKey(undoId), out Before before))
                return null;
            _cache.Remove(GetKey(undoId));

            var oldTasks = before.Tasks.ToDictionary(x => x.Id);
            var tasks = await GetTasks(oldTasks.Keys.ToList(), isDeleted: before.Field == TaskField.Deleted);
            foreach (var task in tasks)
            {
                Restore(before.Field, task, oldTasks[task.Id]);
                task.UpdatedOnUtc = DateTime.UtcNow;
            }
            _ = await _taskRepository.UpdateAsync(tasks);

            if (before.Field is TaskField.Done or TaskField.Stage)
            {
                var ids = tasks.Select(x => x.Id).ToHashSet();
                var completions = before.Completions.Where(x => ids.Contains(x.TaskId)).ToList();
                var oldIds = completions.Select(x => x.Id).ToHashSet();
                var currentIds = (await GetCompletions(ids.ToList())).Select(x => x.Id).ToHashSet();
                await _completionRepository.DeleteManyAsync(x => ids.Contains(x.TaskId) && !oldIds.Contains(x.Id));
                await _completionRepository.InsertManyAsync(completions.Where(x => !currentIds.Contains(x.Id)));
            }
            return new TaskChangeResult(tasks, 0, null);
        }

        private string GetKey(string undoId) => _currentUser.GetCacheKey($"task-undo-{undoId}");

        // Not the ones that are in the trash with their project
        private async Task<IList<ProjectTask>> GetTasks(IList<string> ids, bool isDeleted = false)
        {
            if (isDeleted)
                return await _taskRepository.Table.Where(x => ids.Contains(x.Id) && x.IsDeleted).ToListAsync();
            return await _projectService.GetTasksById(ids);
        }

        private async Task<IList<TaskCompletion>> GetCompletions(IList<string> taskIds) => await _completionRepository.Table.Where(x => taskIds.Contains(x.TaskId)).ToListAsync();

        /// <param name="onlyId">When only one task changes</param>
        /// <returns>Null when the value isn't valid</returns>
        private async Task<Func<ProjectTask, Task>> GetChange(TaskField field, string value, TimeZoneInfo timeZone, string onlyId)
        {
            static Func<ProjectTask, Task> Set(Action<ProjectTask> set) => task =>
            {
                set(task);
                return Task.CompletedTask;
            };

            switch (field)
            {
                case TaskField.Title:
                    // The rows of tasks have one line. Postgres text can't contain \0.
                    var title = value.Replace("\0", "").Trim().ReplaceLineEndings(" ");
                    return title == "" ? null : Set(x => x.Title = title);
                case TaskField.Project:
                    return value != "" && await _projectService.GetProject(value) == null ? null : Set(x => x.ProjectId = value);
                case TaskField.Priority:
                    return Enum.TryParse<TaskPriority>(value, out var priority) && Enum.IsDefined(priority) ? Set(x => x.Priority = priority) : null;
                case TaskField.Effort:
                    return Enum.TryParse<TaskEffort>(value, out var effort) && Enum.IsDefined(effort) ? Set(x => x.Effort = effort) : null;
                case TaskField.Due:
                    var date = NoteBody.ParseDueOn(value);
                    return date == null && value != "" ? null : Set(x =>
                    {
                        // Another date is also another day of the month
                        (x.DueOn, x.Repeat) = (date, x.Repeat?.Split('-')[0]);
                        ProjectService.SetReady(x, timeZone);
                    });
                case TaskField.Repeat:
                    return value is not ("" or TaskRepeat.DAILY) && !TaskRepeat.IsValid(value) ? null : Set(x =>
                    {
                        x.Repeat = value switch
                        {
                            "" => null,
                            TaskRepeat.DAILY => TaskRepeat.IsDaily(x.Repeat) ? x.Repeat : TaskRepeat.EVERY_DAY,
                            // It can also have the day of the month that it is meant for
                            _ => x.Repeat?.Split('-')[0] == value ? x.Repeat : value,
                        };
                        // It has days instead
                        if (TaskRepeat.IsDaily(x.Repeat))
                            x.DueOn = null;
                        ProjectService.SetReady(x, timeZone);
                    });
                case TaskField.Tags:
                case TaskField.AddTags:
                case TaskField.RemoveTags:
                    var tags = await ParseTags(value, onlyId);
                    if (field == TaskField.Tags)
                        return Set(x => x.Tags = [.. tags]);
                    return tags.Count == 0 ? null : Set(x => x.Tags = field == TaskField.AddTags
                        ? x.Tags.Union(tags, StringComparer.OrdinalIgnoreCase).ToList()
                        : x.Tags.Except(tags, StringComparer.OrdinalIgnoreCase).ToList());
                case TaskField.Stage:
                    return Enum.TryParse<TaskStage>(value, out var stage) && Enum.IsDefined(stage) ? x => SetStage(x, stage, timeZone) : null;
            }

            if (!bool.TryParse(value, out var isOn))
                return null;
            return field switch
            {
                TaskField.ToDo => Set(x => x.IsToDo = isOn),
                TaskField.Waiting => Set(x => ProjectService.SetWaiting(x, isOn, x.WaitingFor)),
                TaskField.Reward => Set(x => x.IsReward = isOn),
                TaskField.Done => x => _projectService.SetDone(x, isOn, timeZone),
                TaskField.Reviewed => Set(x => { }),
                TaskField.Deleted => isOn ? Set(x => x.IsDeleted = true) : null,
                _ => null,
            };
        }

        private async Task SetStage(ProjectTask task, TaskStage stage, TimeZoneInfo timeZone)
        {
            await _projectService.SetDone(task, stage == TaskStage.Done, timeZone);
            TaskBoard.SetStage(task, stage);
        }

        private static void Restore(TaskField field, ProjectTask task, ProjectTask old)
        {
            switch (field)
            {
                case TaskField.Title: task.Title = old.Title; break;
                case TaskField.Project: task.ProjectId = old.ProjectId; break;
                case TaskField.Priority: task.Priority = old.Priority; break;
                case TaskField.Effort: task.Effort = old.Effort; break;
                case TaskField.ToDo: task.IsToDo = old.IsToDo; break;
                case TaskField.Tags:
                case TaskField.AddTags:
                case TaskField.RemoveTags:
                    task.Tags = old.Tags;
                    break;
                case TaskField.Reward: task.IsReward = old.IsReward; break;
                case TaskField.Deleted: task.IsDeleted = false; break;
                case TaskField.Waiting:
                    (task.IsWaitingOn, task.WaitingFor, task.WaitingSinceUtc) = (old.IsWaitingOn, old.WaitingFor, old.WaitingSinceUtc);
                    break;
                case TaskField.Stage:
                    Restore(TaskField.ToDo, task, old);
                    Restore(TaskField.Waiting, task, old);
                    Restore(TaskField.Done, task, old);
                    break;
                case TaskField.Done:
                    task.StartedOnUtc = old.StartedOnUtc;
                    Restore(TaskField.Due, task, old);
                    break;
                case TaskField.Due:
                case TaskField.Repeat:
                    (task.DueOn, task.Repeat, task.CompletedOnUtc, task.ReadyOnUtc) = (old.DueOn, old.Repeat, old.CompletedOnUtc, old.ReadyOnUtc);
                    break;
            }
        }
    }
}
