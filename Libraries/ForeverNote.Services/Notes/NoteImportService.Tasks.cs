using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    // The alerts, projects, tasks, hats and the bingo card
    public partial class NoteImportService
    {
        /// <summary>
        /// Only of notes that are new: an alert that is gone from another one was removed
        /// </summary>
        private async Task ImportAlerts(Note note, List<NoteExportData.AlertData> items, NoteImportResult result)
        {
            var now = DateTime.UtcNow;
            var alerts = new List<NoteAlert>();
            // The same years as in the app
            foreach (var item in items?.Where(x => x?.StartOnUtc.Year is >= 2000 and <= 2999) ?? [])
            {
                var alert = new NoteAlert
                {
                    NoteId = note.Id,
                    Message = Limit(Clean(item.Message), NoteAlertService.MAX_MESSAGE_LENGTH),
                    Delivery = GetValue<NoteAlertDelivery>(item.Delivery),
                    StartOnUtc = GetTime(item.StartOnUtc),
                    TimeZoneId = Clean(item.TimeZoneId),
                    Repeat = NoteAlertTime.IsRepeat(item.Repeat) ? item.Repeat : null,
                    NextOnUtc = GetTime(item.NextOnUtc),
                    RangOnUtc = GetTime(item.RangOnUtc),
                };
                // An old export would let all of them go off at once
                if (alert.NextOnUtc <= now)
                {
                    alert.NextOnUtc = NoteAlertTime.GetNext(alert.StartOnUtc, alert.TimeZoneId, alert.Repeat, now);
                    if (alert.NextOnUtc == null)
                        result.AlertsPassed++;
                }
                alerts.Add(alert);
            }
            await _alertRepository.InsertManyAsync(alerts);
            result.AlertsAdded += alerts.Count;
        }

        private async Task ImportTasks(
            NoteExportData data, Dictionary<string, string> notebookIds, Dictionary<string, string> noteIds, NoteImportResult result, CancellationToken cancellationToken)
        {
            // Read once, there can be thousands of tasks. The ones that are used here keep the way they are written.
            var tagsInUse = (await _projectRepository.Table.Select(x => x.Tags).ToListAsync(cancellationToken))
                .Concat(await _taskRepository.Table.Select(x => x.Tags).ToListAsync(cancellationToken)).SelectMany(x => x ?? [])
                .Concat((await _noteService.GetTagsInUse()).Select(x => x.Name)).Distinct().ToList();
            List<string> GetTags(List<string> tags) => tags is not { Count: > 0 } ? [] : TagText.Parse(Clean(string.Join(',', tags)), tagsInUse).ToList();

            // Projects. One with the same name is the same, just like a notebook.
            var projects = await _projectRepository.Table.ToListAsync(cancellationToken);
            ProjectTree.Link(projects);
            var projectIds = new Dictionary<string, string>();
            var newProjects = new List<Project>();
            var projectItems = data.Projects.Where(x => !string.IsNullOrEmpty(x.Id)).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
            foreach (var item in projectItems.Values)
                _ = ImportProject(item, []);

            // The project that it is part of goes first
            Project ImportProject(NoteExportData.ProjectData item, HashSet<string> children)
            {
                if (projectIds.TryGetValue(item.Id, out var newId))
                    return projects.Find(x => x.Id == newId);

                var project = projects.Find(x => x.Id == item.Id);
                if (project == null)
                {
                    // At the top level, also when it is inside itself, or when nobody would find it because the other one is in the trash
                    _ = children.Add(item.Id);
                    var parent = projectItems.TryGetValue(item.ParentId ?? "", out var parentItem) && !children.Contains(parentItem.Id) ? ImportProject(parentItem, children) : null;
                    if (parent?.IsInTrash == true)
                        parent = null;
                    var name = OneLine(item.Name);
                    project = projects.Find(x => !x.IsInTrash && x.Parent == parent && string.Equals(x.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)) ?? AddProject(item, name, parent);
                }
                projectIds[item.Id] = project.Id;
                return project;
            }

            Project AddProject(NoteExportData.ProjectData item, string name, Project parent)
            {
                var project = new Project
                {
                    Id = GetId(item.Id),
                    ParentId = parent?.Id ?? "",
                    Parent = parent,
                    Name = name,
                    Description = Clean(item.Description),
                    Status = GetValue<ProjectStatus>(item.Status),
                    IsOngoing = item.IsOngoing,
                    Priority = GetValue<TaskPriority>(item.Priority),
                    IsReward = item.IsReward,
                    NotebookId = notebookIds.GetValueOrDefault(item.NotebookId ?? "") ?? "",
                    Tags = GetTags(item.Tags),
                    CreatedOnUtc = GetTime(item.CreatedOnUtc),
                    UpdatedOnUtc = GetTime(item.UpdatedOnUtc),
                };
                projects.Add(project);
                newProjects.Add(project);
                return project;
            }
            await _projectRepository.InsertManyAsync(newProjects);
            result.ProjectsAdded = newProjects.Count;
            var trashedProjectIds = projects.Where(x => x.IsInTrash).Select(x => x.Id).ToHashSet();

            // Tasks
            var isInTrash = await _taskRepository.Table.ToDictionaryAsync(x => x.Id, x => x.IsDeleted || trashedProjectIds.Contains(x.ProjectId), cancellationToken);
            // The daily ones come after the ones that are here
            var lastOrder = await _taskRepository.Table.MaxAsync(x => (int?)x.DailyOrder, cancellationToken) ?? 0;
            var taskIds = isInTrash.Keys.ToDictionary(x => x);
            var newTasks = new List<ProjectTask>();
            var newCompletions = new List<TaskCompletion>();
            foreach (var item in data.Tasks)
            {
                var projectId = projectIds.GetValueOrDefault(item.ProjectId ?? "") ?? "";
                if (isInTrash.TryGetValue(item.Id ?? "", out var isDeleted) || trashedProjectIds.Contains(projectId))
                {
                    // Nobody would find one that is added to a project in the trash
                    if (isDeleted || trashedProjectIds.Contains(projectId))
                        result.TasksInTrash++;
                    else
                        result.TasksSkipped++;
                    continue;
                }

                var task = new ProjectTask
                {
                    Id = GetId(item.Id),
                    ProjectId = projectId,
                    Title = OneLine(item.Title),
                    Description = Clean(item.Description),
                    Effort = GetValue<TaskEffort>(item.Effort),
                    Priority = GetValue<TaskPriority>(item.Priority),
                    IsToDo = item.IsToDo,
                    StartedOnUtc = GetTime(item.StartedOnUtc),
                    IsWaitingOn = item.IsWaitingOn,
                    WaitingFor = Clean(item.WaitingFor),
                    WaitingSinceUtc = GetTime(item.WaitingSinceUtc),
                    IsReward = item.IsReward,
                    DueOn = item.DueOn,
                    NoteIds = (item.NoteIds ?? []).Select(x => noteIds.GetValueOrDefault(x ?? "")).Where(x => x != null).Distinct().ToList(),
                    Tags = GetTags(item.Tags),
                    CompletedOnUtc = GetTime(item.CompletedOnUtc),
                    Repeat = TaskRepeat.IsValid(item.Repeat) ? item.Repeat : null,
                    DailyOrder = item.DailyOrder > 0 ? lastOrder + item.DailyOrder : 0,
                    CreatedOnUtc = GetTime(item.CreatedOnUtc),
                    UpdatedOnUtc = GetTime(item.UpdatedOnUtc),
                };
                // Without a time it would never come back
                if (task.CompletedOnUtc != null && task.Repeat != null)
                    task.ReadyOnUtc = GetTime(item.ReadyOnUtc) ?? DateTime.UtcNow;
                newTasks.Add(task);
                newCompletions.AddRange((item.Completions ?? []).Where(x => x != null).Select(x => new TaskCompletion
                {
                    TaskId = task.Id,
                    DoneOnUtc = GetTime(x.DoneOnUtc),
                    DueOn = x.DueOn,
                    Repeat = TaskRepeat.IsValid(x.Repeat) ? x.Repeat : null,
                }));
                // The file could have it twice
                isInTrash[task.Id] = false;
                _ = taskIds.TryAdd(item.Id ?? "", task.Id);
            }
            await _taskRepository.InsertManyAsync(newTasks);
            await _completionRepository.InsertManyAsync(newCompletions);
            result.TasksAdded = newTasks.Count;

            // Hats
            var hats = await _hatRepository.Table.ToListAsync(cancellationToken);
            var hatIds = new Dictionary<string, string>();
            var newHats = new List<Hat>();
            foreach (var item in data.Hats)
            {
                var name = OneLine(item.Name);
                var hat = hats.Find(x => x.Id == item.Id) ?? hats.Find(x => string.Equals(x.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (hat == null)
                {
                    hat = new Hat
                    {
                        Id = GetId(item.Id),
                        Name = name,
                        // One that is gone stays, or a hat with only that one would have all tasks
                        ProjectIds = (item.ProjectIds ?? []).Select(x => string.IsNullOrEmpty(x) ? "" : projectIds.GetValueOrDefault(x) ?? Clean(x)).Distinct().ToList(),
                        Priorities = (item.Priorities ?? []).Select(x => (int)GetValue<TaskPriority>(x)).Distinct().ToList(),
                        Efforts = (item.Efforts ?? []).Select(x => (int)GetValue<TaskEffort>(x)).Distinct().ToList(),
                        IsToDo = item.IsToDo,
                        IsReward = item.IsReward,
                        IsRepeating = item.IsRepeating,
                        SkippedTaskIds = [],
                    };
                    hats.Add(hat);
                    newHats.Add(hat);
                }
                _ = hatIds.TryAdd(item.Id ?? "", hat.Id);
            }
            await _hatRepository.InsertManyAsync(newHats);
            result.HatsAdded = newHats.Count;

            // There is one card at a time
            if (data.Bingo is { } bingo && BingoService.Sizes.Contains(bingo.Size) && bingo.TaskIds?.Count == bingo.Size * bingo.Size && !await _bingoRepository.Table.AnyAsync(cancellationToken))
            {
                _ = await _bingoRepository.InsertAsync(new BingoCard
                {
                    Size = bingo.Size,
                    TaskIds = bingo.TaskIds.Select(x => string.IsNullOrEmpty(x) ? "" : taskIds.GetValueOrDefault(x) ?? Clean(x)).ToList(),
                    HatId = hatIds.GetValueOrDefault(bingo.HatId ?? ""),
                    RewardId = taskIds.GetValueOrDefault(bingo.RewardId ?? ""),
                    RewardTakenOnUtc = GetTime(bingo.RewardTakenOnUtc),
                    CreatedOnUtc = GetTime(bingo.CreatedOnUtc),
                });
                result.IsBingoAdded = true;
            }
        }

        private static string OneLine(string text) => Clean(text)?.ReplaceLineEndings(" ").Trim() is { Length: > 0 } line ? line : "(no title)";

        private static string Limit(string text, int length) => text?.Length > length ? text[..length] : text;

        // Not Enum.TryParse alone, which also takes a number that doesn't exist
        private static TEnum GetValue<TEnum>(string name) where TEnum : struct, Enum => Enum.TryParse<TEnum>(name, true, out var value) && Enum.IsDefined(value) ? value : default;

        private static DateTime? GetTime(DateTime? time) => time == null ? null : GetTime(time.Value);
    }
}
