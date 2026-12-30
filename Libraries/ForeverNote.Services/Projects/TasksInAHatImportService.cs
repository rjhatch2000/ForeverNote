using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Row = ForeverNote.Services.Projects.TasksInAHatExport.Row;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// Brings the projects, tasks and hats of another app, Tasks in a Hat, over
    /// </summary>
    public class TasksInAHatImportService
    {
        public const int MAX_MEGABYTES = 100;

        // One at a time, so two imports of the same file don't both add the tasks
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly ForeverNoteDbContext _context;
        private readonly OwnedIds _ownedIds;
        private Dictionary<string, string> _replacements = [];
        private readonly IRepository<Project> _projectRepository;
        private readonly IRepository<ProjectTask> _taskRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;
        private readonly IRepository<Hat> _hatRepository;

        public TasksInAHatImportService(
            ForeverNoteDbContext context, OwnedIds ownedIds, IRepository<Project> projectRepository, IRepository<ProjectTask> taskRepository,
            IRepository<TaskCompletion> completionRepository, IRepository<Hat> hatRepository)
        {
            _context = context;
            _ownedIds = ownedIds;
            _projectRepository = projectRepository;
            _taskRepository = taskRepository;
            _completionRepository = completionRepository;
            _hatRepository = hatRepository;
        }

        /// <param name="isReplacing">Also changes what was imported before to what is in this file</param>
        /// <param name="isCheck">Only tells what it would do</param>
        /// <param name="timeZone">Where the browser is</param>
        /// <exception cref="TaskImportException"></exception>
        public async Task<TaskImportResult> Import(Stream file, bool isReplacing, bool isCheck, TimeZoneInfo timeZone)
        {
            var export = await TasksInAHatExport.Read(file);

            await _lock.WaitAsync();
            try
            {
                // All of it or nothing
                await using var transaction = await _context.Database.BeginTransactionAsync();
                var result = new TaskImportResult();
                await Import(export, result, isReplacing, isCheck, timeZone);
                await transaction.CommitAsync();
                return result;
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private async Task Import(TasksInAHatExport export, TaskImportResult result, bool isReplacing, bool isCheck, TimeZoneInfo timeZone)
        {
            var priorities = export["Priority"].Where(x => x.GetId("Id") != null).DistinctBy(x => x.GetId("Id")).ToDictionary(x => x.GetId("Id"), x => x.GetText("Title"));
            var efforts = export["Effort"].Where(x => x.GetId("Id") != null).DistinctBy(x => x.GetId("Id")).ToDictionary(x => x.GetId("Id"), x => x.GetText("Title"));

            // Another user can have imported the same tasks
            _replacements = await _ownedIds.GetReplacements(new[] { "Project", "TaskItem", "RecurringTaskHistory", "DailyTask", "Hat" }
                .SelectMany(x => GetRows(export, x)).Select(x => Hash(x.GetId("Id"))));

            // Projects
            var projects = GetRows(export, "Project").Select(x => GetProject(x, priorities)).ToList();
            var oldProjects = (await _projectRepository.Table.ToListAsync()).ToDictionary(x => x.Id);
            var newProjects = projects.Where(x => !oldProjects.ContainsKey(x.Id)).ToList();
            var projectIds = projects.Select(x => x.Id).ToHashSet();

            // Tasks
            var completions = GetCompletions(export);
            var completionsByTask = completions.ToLookup(x => x.TaskId);
            var rows = GetRows(export, "TaskItem").ToList();
            var tasks = rows.Select(x => GetTask(x, priorities, efforts, projectIds, completionsByTask, timeZone)).ToList();
            SetDailyOrder(rows, tasks, projects);
            var taskIds = tasks.Select(x => x.Id).ToHashSet();
            var oldTasks = (await _taskRepository.Table.ToListAsync()).ToDictionary(x => x.Id);
            var newTasks = tasks.Where(x => !oldTasks.ContainsKey(x.Id)).ToList();
            var newTaskIds = newTasks.Select(x => x.Id).ToHashSet();

            // Of tasks that were here already only when they are replaced: they can have a history of their own since
            var oldCompletionIds = (await _completionRepository.Table.Select(x => x.Id).ToListAsync()).ToHashSet();
            var newCompletions = completions
                .Where(x => taskIds.Contains(x.TaskId) && (isReplacing || newTaskIds.Contains(x.TaskId)) && !oldCompletionIds.Contains(x.Id))
                .ToList();

            // Hats
            var hats = GetHats(export, priorities, efforts, projectIds, taskIds, result.Remarks);
            var oldHatIds = (await _hatRepository.Table.Select(x => x.Id).ToListAsync()).ToHashSet();
            var newHats = hats.Where(x => !oldHatIds.Contains(x.Id)).ToList();

            result.ProjectsAdded = newProjects.Count;
            result.TasksAdded = newTasks.Count;
            result.DoneTasksAdded = newTasks.Count(x => x.CompletedOnUtc != null && x.Repeat == null);
            result.CompletionsAdded = newCompletions.Count;
            result.HatsAdded = newHats.Count;
            result.AddedToTrash = newProjects.Count(x => x.IsDeleted) + newTasks.Count(x => x.IsDeleted);
            result.AlreadyHere = projects.Count + tasks.Count + hats.Count - newProjects.Count - newTasks.Count - newHats.Count;
            AddRemarks(result.Remarks, rows, tasks, export["Project"], priorities, efforts);

            var replacedProjects = new List<Project>();
            if (isReplacing)
            {
                foreach (var project in projects.Where(x => oldProjects.ContainsKey(x.Id)))
                {
                    // Tasks in a Hat doesn't have these
                    var old = oldProjects[project.Id];
                    (project.Status, project.IsOngoing, project.NotebookId) = (old.Status, old.IsOngoing, old.NotebookId);
                    (project.ParentId, project.NavigationExpanded) = (old.ParentId, old.NavigationExpanded);
                    replacedProjects.Add(project);
                }
                foreach (var task in tasks.Where(x => oldTasks.ContainsKey(x.Id)))
                {
                    var old = oldTasks[task.Id];
                    task.NoteIds = old.NoteIds;
                    if (task.IsWaitingOn)
                        (task.WaitingFor, task.WaitingSinceUtc) = (old.WaitingFor, old.WaitingSinceUtc);
                    result.ReplacedTasks.Add(task);
                }
            }
            if (isCheck)
                return;

            await _projectRepository.InsertManyAsync(newProjects);
            await _taskRepository.InsertManyAsync(newTasks);
            await _completionRepository.InsertManyAsync(newCompletions);
            await _hatRepository.InsertManyAsync(newHats);
            _ = await _projectRepository.UpdateAsync(replacedProjects);
            _ = await _taskRepository.UpdateAsync(result.ReplacedTasks);
        }

        // A row can be in the file twice when it was put together by hand
        private static IEnumerable<Row> GetRows(TasksInAHatExport export, string table) => export[table].Where(x => x.GetId("Id") != null).DistinctBy(x => x.GetId("Id"));

        /// <summary>
        /// Always the same one for the same row, so a second import knows what is here already
        /// </summary>
        private string GetNewId(string id) => id == null ? "" : _replacements.GetValueOrDefault(Hash(id)) ?? Hash(id);

        private static string Hash(string id) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes("TasksInAHat " + id)))[..24];

        private static string OneLine(string text) => text == "" ? "(no title)" : text.ReplaceLineEndings(" ");

        private static TEnum Find<TEnum>(string id, Dictionary<string, string> names) where TEnum : struct, Enum
        {
            // Not Enum.TryParse, which also takes a number: a priority can be called 1
            var name = names.GetValueOrDefault(id ?? "") ?? "";
            return Enum.GetValues<TEnum>().FirstOrDefault(x => x.ToString().Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsWaiting(string priorityId, Dictionary<string, string> priorities)
        {
            return string.Equals(priorities.GetValueOrDefault(priorityId ?? ""), "Waiting", StringComparison.OrdinalIgnoreCase);
        }

        private Project GetProject(Row row, Dictionary<string, string> priorities)
        {
            var createdOn = row.GetTime("CreatedOnUtc") ?? DateTime.UtcNow;
            return new Project
            {
                Id = GetNewId(row.GetId("Id")),
                Name = OneLine(row.GetText("Title")),
                Description = row.GetText("Description"),
                Priority = Find<TaskPriority>(row.GetId("PriorityId"), priorities),
                IsReward = row.Is("IsReward"),
                NotebookId = "",
                IsDeleted = row.Is("Deleted"),
                CreatedOnUtc = createdOn,
                UpdatedOnUtc = row.GetTime("UpdatedOnUtc") ?? createdOn,
            };
        }

        private ProjectTask GetTask(
            Row row, Dictionary<string, string> priorities, Dictionary<string, string> efforts, HashSet<string> projectIds, ILookup<string, TaskCompletion> completions, TimeZoneInfo timeZone)
        {
            var createdOn = row.GetTime("CreatedOnUtc") ?? DateTime.UtcNow;
            var updatedOn = row.GetTime("UpdatedOnUtc") ?? createdOn;
            var projectId = GetNewId(row.GetId("ProjectId"));
            var isDaily = row.Is("IsDailyTask");
            // There a repeating task that is marked as done doesn't come back
            var isDone = row.Is("IsCompleted") && !isDaily;
            var task = new ProjectTask
            {
                Id = GetNewId(row.GetId("Id")),
                ProjectId = projectIds.Contains(projectId) ? projectId : "",
                Title = OneLine(row.GetText("Title")),
                Description = row.GetText("Description"),
                Priority = Find<TaskPriority>(row.GetId("PriorityId"), priorities),
                Effort = Find<TaskEffort>(row.GetId("EffortId"), efforts),
                IsToDo = row.Is("IsToDo"),
                IsReward = row.Is("IsReward"),
                IsWaitingOn = row.Is("IsWaitingOn") || IsWaiting(row.GetId("PriorityId"), priorities),
                // The day as it was chosen, whatever the time zone
                DueOn = !isDaily && row.GetTime("DueDate") is { } due ? DateOnly.FromDateTime(due) : null,
                CompletedOnUtc = isDone ? row.GetTime("CompletedDate") ?? updatedOn : null,
                Repeat = isDaily ? TaskRepeat.EVERY_DAY : row.Is("IsRecurring") && !isDone ? GetRepeat(row) : null,
                IsDeleted = row.Is("Deleted"),
                CreatedOnUtc = createdOn,
                UpdatedOnUtc = updatedOn,
            };

            var lastDone = completions[task.Id].Max(x => (DateTime?)x.DoneOnUtc);
            if (task.Repeat != null && lastDone != null && TaskRepeat.GetReady(lastDone.Value, task.Repeat, timeZone) > DateTime.UtcNow)
            {
                // It still rests
                task.CompletedOnUtc = lastDone;
                if (task.DueOn != null)
                    (task.DueOn, task.Repeat) = TaskRepeat.GetNext(task.DueOn.Value, task.Repeat, TaskRepeat.GetDay(lastDone.Value, timeZone));
                ProjectService.SetReady(task, timeZone);
            }
            return task;
        }

        /// <summary>
        /// The shortest here is an hour, and the largest number 99
        /// </summary>
        private static string GetRepeat(Row row)
        {
            var count = Math.Max(row.GetInt("RecurringCooldownTimeAmount") ?? 0, 0);
            var unit = row.GetInt("RecurringCooldownTimeframeId") switch
            {
                4 => "d",
                5 => "w",
                6 => "m",
                7 => "y",
                _ => "h",
            };
            if (unit == "h")
            {
                count = row.GetInt("RecurringCooldownTimeframeId") switch
                {
                    1 => RoundUp(count, 3600),
                    2 => RoundUp(count, 60),
                    3 => count,
                    _ => 0, // Without a cooldown
                };
            }
            count = Math.Max(count, 1);
            while (count > 99 && unit != "y")
                (count, unit) = unit switch { "h" => (RoundUp(count, 24), "d"), "d" => (RoundUp(count, 7), "w"), "w" => (RoundUp(count, 52), "y"), _ => (RoundUp(count, 12), "y") };
            return TaskRepeat.Create(Math.Min(count, 99), unit);
        }

        private static int RoundUp(int count, int size) => (int)Math.Ceiling(count / (double)size);

        /// <summary>
        /// When the repeating and the daily tasks were done
        /// </summary>
        private List<TaskCompletion> GetCompletions(TasksInAHatExport export)
        {
            TaskCompletion Get(Row row, DateTime? time) => new()
            {
                Id = GetNewId(row.GetId("Id")),
                TaskId = GetNewId(row.GetId("TaskItemId")),
                DoneOnUtc = time ?? DateTime.MinValue,
                CreatedOnUtc = time ?? DateTime.MinValue,
                UpdatedOnUtc = time ?? DateTime.MinValue,
            };

            return GetRows(export, "RecurringTaskHistory").Select(x => Get(x, x.GetTime("CompletedOnUtc")))
                // The middle of the day when only the day is known, so it is that day in most time zones
                .Concat(GetRows(export, "DailyTask").Where(x => x.Is("IsCompleted")).Select(x => Get(x, x.GetTime("CompletedDateTime") ?? x.GetTime("DateValue")?.AddHours(12))))
                .Where(x => x.DoneOnUtc != DateTime.MinValue)
                .DistinctBy(x => x.Id)
                .ToList();
        }

        /// <summary>
        /// The daily tasks stay in the order of Tasks in a Hat
        /// </summary>
        private static void SetDailyOrder(List<Row> rows, List<ProjectTask> tasks, List<Project> projects)
        {
            var names = projects.ToDictionary(x => x.Id, x => x.Name);
            var daily = tasks.Zip(rows)
                .Where(x => TaskRepeat.IsDaily(x.First.Repeat))
                .OrderBy(x => x.Second.GetInt("DailyTaskSortOrder") ?? 0)
                .ThenBy(x => names.GetValueOrDefault(x.First.ProjectId) ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.First.Title, StringComparer.OrdinalIgnoreCase);
            var order = 0;
            foreach (var (task, _) in daily)
                task.DailyOrder = ++order;
        }

        private List<Hat> GetHats(
            TasksInAHatExport export, Dictionary<string, string> priorities, Dictionary<string, string> efforts, HashSet<string> projectIds, HashSet<string> taskIds, IList<string> remarks)
        {
            static bool? GetChoice(Row row, string name) => row.GetInt(name) switch { 1 => true, 0 => false, _ => null };

            var hats = new List<Hat>();
            foreach (var row in GetRows(export, "Hat"))
            {
                var id = row.GetId("Id");
                List<string> GetIds(string table, string column) => export[table].Where(x => x.GetId("HatId") == id).Select(x => x.GetId(column)).Where(x => x != null).Distinct().ToList();

                var hatPriorities = GetIds("HatPriority", "PriorityId");
                var hatEfforts = GetIds("HatEffort", "EffortId");
                var hatProjects = GetIds("HatProject", "ProjectId");
                var createdOn = row.GetTime("CreatedOnUtc") ?? DateTime.UtcNow;
                var taskId = GetNewId(row.GetId("SelectedTaskItemId"));
                var hat = new Hat
                {
                    Id = GetNewId(id),
                    Name = OneLine(row.GetText("Title")),
                    Priorities = hatPriorities.Select(x => (int)Find<TaskPriority>(x, priorities)).Where(x => x != 0).Distinct().ToList(),
                    Efforts = hatEfforts.Where(x => IsKnownEffort(x, efforts)).Select(x => (int)Find<TaskEffort>(x, efforts)).Distinct().ToList(),
                    ProjectIds = hatProjects.Select(GetNewId).Where(projectIds.Contains).ToList(),
                    IsToDo = GetChoice(row, "ToDoStatusId"),
                    IsReward = GetChoice(row, "RewardStatusId"),
                    IsRepeating = GetChoice(row, "RecurringStatusId"),
                    TaskId = taskIds.Contains(taskId) ? taskId : null,
                    CreatedOnUtc = createdOn,
                    UpdatedOnUtc = row.GetTime("UpdatedOnUtc") ?? createdOn,
                };

                // Without its choices it would have all tasks instead
                var isEmptied = (hatPriorities.Count > 0 && hat.Priorities.Count == 0) || (hatEfforts.Count > 0 && hat.Efforts.Count == 0) || (hatProjects.Count > 0 && hat.ProjectIds.Count == 0);
                if (row.GetInt("CompletedStatusId") == 1)
                    remarks.Add($"The hat \"{hat.Name}\" is left out: it is for tasks that are done, and a hat here only has open tasks.");
                else if (isEmptied)
                    remarks.Add($"The hat \"{hat.Name}\" is left out: what it is for doesn't exist here.");
                else
                    hats.Add(hat);
            }
            return hats;
        }

        private static bool IsKnownEffort(string id, Dictionary<string, string> efforts)
        {
            return Find<TaskEffort>(id, efforts) != TaskEffort.None || IsNone(efforts.GetValueOrDefault(id ?? ""));
        }

        private static bool IsNone(string name) => name?.ToLowerInvariant() is null or "" or "unknown" or "none";

        private static void AddRemarks(
            IList<string> remarks, List<Row> rows, List<ProjectTask> tasks, IReadOnlyList<Row> projects, Dictionary<string, string> priorities, Dictionary<string, string> efforts)
        {
            static string Count(int count) => count == 1 ? "1 task" : $"{count} tasks";

            var waiting = rows.Count(x => IsWaiting(x.GetId("PriorityId"), priorities));
            if (waiting > 0)
                remarks.Add($"{Count(waiting)} with the priority Waiting: on the Waiting On list, without a priority.");
            var waitingProjects = projects.Count(x => IsWaiting(x.GetId("PriorityId"), priorities));
            if (waitingProjects > 0)
                remarks.Add($"{waitingProjects} {(waitingProjects == 1 ? "project" : "projects")} with the priority Waiting: without a priority. You can put a project on hold yourself.");

            var unknown = rows.Concat(projects).Select(x => x.GetId("PriorityId"))
                .Where(x => x != null && Find<TaskPriority>(x, priorities) == TaskPriority.None && !IsWaiting(x, priorities))
                .Select(x => priorities.GetValueOrDefault(x))
                .Concat(rows.Select(x => x.GetId("EffortId")).Where(x => x != null && !IsKnownEffort(x, efforts)).Select(x => efforts.GetValueOrDefault(x)))
                .Where(x => !IsNone(x)).Distinct().ToList();
            if (unknown.Count > 0)
                remarks.Add($"These priorities and efforts don't exist here, and become empty: {string.Join(", ", unknown)}.");

            var rounded = rows.Zip(tasks).Count(x => x.First.Is("IsRecurring") && x.Second.Repeat != null && !x.First.Is("IsDailyTask") &&
                (x.First.GetInt("RecurringCooldownTimeframeId") is not >= 3 || x.First.GetInt("RecurringCooldownTimeAmount") is not (>= 1 and <= 99)));
            if (rounded > 0)
                remarks.Add($"{Count(rounded)} with a cooldown that can't be the same here: rounded up, to at least an hour.");
        }
    }
}
