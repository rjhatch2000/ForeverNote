using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    // The projects, tasks, hats and the bingo card
    public partial class NoteExportService
    {
        /// <param name="notePaths">Of the pages, by the id of the note</param>
        /// <param name="folder">Null when there are no projects and tasks</param>
        private async Task ExportTasks(
            ZipArchive zip, NoteExportData data, StringBuilder index, IList<Project> projects, IList<ProjectTask> tasks, Dictionary<string, Notebook> notebooks,
            IEnumerable<Note> notes, Dictionary<string, string> notePaths, string folder, CancellationToken cancellationToken)
        {
            var completions = (await _completionRepository.Table.OrderBy(x => x.DoneOnUtc).ToListAsync(cancellationToken)).ToLookup(x => x.TaskId);
            data.Projects = projects.Select(x => new NoteExportData.ProjectData
            {
                Id = x.Id,
                ParentId = x.ParentId,
                Name = x.Name,
                Description = x.Description,
                Status = x.Status.ToString(),
                IsOngoing = x.IsOngoing,
                Priority = x.Priority.ToString(),
                IsReward = x.IsReward,
                NotebookId = x.NotebookId,
                Tags = x.Tags.ToList(),
                CreatedOnUtc = x.CreatedOnUtc,
                UpdatedOnUtc = x.UpdatedOnUtc,
            }).ToList();
            data.Tasks = tasks.Select(x => new NoteExportData.TaskData
            {
                Id = x.Id,
                ProjectId = x.ProjectId,
                Title = x.Title,
                Description = x.Description,
                Effort = x.Effort.ToString(),
                Priority = x.Priority.ToString(),
                IsToDo = x.IsToDo,
                StartedOnUtc = x.StartedOnUtc,
                IsWaitingOn = x.IsWaitingOn,
                WaitingFor = x.WaitingFor,
                WaitingSinceUtc = x.WaitingSinceUtc,
                IsReward = x.IsReward,
                DueOn = x.DueOn,
                NoteIds = x.NoteIds.ToList(),
                Tags = x.Tags.ToList(),
                CompletedOnUtc = x.CompletedOnUtc,
                Repeat = x.Repeat,
                DailyOrder = x.DailyOrder,
                ReadyOnUtc = x.ReadyOnUtc,
                CreatedOnUtc = x.CreatedOnUtc,
                UpdatedOnUtc = x.UpdatedOnUtc,
                Completions = completions[x.Id].Select(c => new NoteExportData.CompletionData { DoneOnUtc = c.DoneOnUtc, DueOn = c.DueOn, Repeat = c.Repeat }).ToList(),
            }).ToList();
            data.Hats = (await _hatService.GetHats()).Select(x => new NoteExportData.HatData
            {
                Id = x.Id,
                Name = x.Name,
                ProjectIds = x.ProjectIds.ToList(),
                Priorities = x.Priorities.Select(p => ((TaskPriority)p).ToString()).ToList(),
                Efforts = x.Efforts.Select(e => ((TaskEffort)e).ToString()).ToList(),
                IsToDo = x.IsToDo,
                IsReward = x.IsReward,
                IsRepeating = x.IsRepeating,
            }).ToList();
            if (await _bingoService.GetState() is { Card: var card })
            {
                data.Bingo = new NoteExportData.BingoData
                {
                    Size = card.Size,
                    TaskIds = card.TaskIds.ToList(),
                    HatId = card.HatId,
                    RewardId = card.RewardId,
                    RewardTakenOnUtc = card.RewardTakenOnUtc,
                    CreatedOnUtc = card.CreatedOnUtc,
                };
            }

            // The pages to read
            if (folder == null)
                return;
            var titles = notes.ToDictionary(x => x.Id, GetTitle);
            var projectIds = projects.Select(x => x.Id).ToHashSet();
            var tasksByProject = tasks.ToLookup(x => projectIds.Contains(x.ProjectId ?? "") ? x.ProjectId : "");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _ = index.Append("<h2>Projects</h2>\n<ul>\n");
            foreach (var project in projects)
                await AddProject(project, project.PathName, tasksByProject[project.Id].ToList());
            if (tasksByProject[""].Any())
                await AddProject(null, "Tasks without a project", tasksByProject[""].ToList());

            _ = index.Append("</ul>\n");

            async Task AddProject(Project project, string name, List<ProjectTask> projectTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var html = new StringBuilder();
                if (project != null)
                {
                    _ = html.Append("<p class=\"info\">");
                    if (project.Status != ProjectStatus.Active)
                        _ = html.Append($"{(project.Status == ProjectStatus.OnHold ? "On hold" : "Finished")}<br>\n");
                    if (project.Priority != TaskPriority.None)
                        _ = html.Append($"Priority: {project.Priority}<br>\n");
                    if (project.Tags.Count > 0)
                        _ = html.Append($"Tags: {Encode(string.Join(", ", project.Tags))}<br>\n");
                    if (notebooks.TryGetValue(project.NotebookId ?? "", out var notebook))
                        _ = html.Append($"Notebook: {Encode(notebook.Name)}<br>\n");
                    _ = html.Append($"Created: {Format(project.CreatedOnUtc)}</p>\n<p class=\"lines\">{Encode(project.Description)}</p>\n");
                }
                foreach (var isDone in new[] { false, true })
                {
                    var part = projectTasks.Where(x => x.CompletedOnUtc != null == isDone).ToList();
                    if (part.Count > 0)
                        _ = html.Append($"<h2>{(isDone ? "Done" : "To do")}</h2>\n<ul class=\"checklist\">\n{string.Concat(part.Select(GetHtml))}</ul>\n");
                }

                var fileName = GetFileName(name, ".html", names);
                await AddPage(zip, folder + fileName, name, html.ToString(), project?.UpdatedOnUtc ?? DateTime.UtcNow, cancellationToken);
                _ = index.Append($"<li><a href=\"{GetUrl(folder + fileName)}\">{Encode(name)}</a> <span class=\"info\">{Count(projectTasks.Count, "task")}</span></li>\n");
            }

            string GetHtml(ProjectTask task)
            {
                string[] details =
                [
                    task.Priority == TaskPriority.None ? null : $"Priority: {task.Priority}",
                    task.Effort == TaskEffort.None ? null : $"Effort: {task.Effort}",
                    task.DueOn == null ? null : $"Due: {task.DueOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                    task.Repeat == null ? null : $"Repeats: {TaskRepeat.Describe(task.Repeat)}",
                    !task.IsWaitingOn ? null : string.IsNullOrEmpty(task.WaitingFor) ? "Waiting" : $"Waiting on: {task.WaitingFor}",
                    task.IsReward ? "Reward" : null,
                    task.Tags.Count == 0 ? null : $"Tags: {string.Join(", ", task.Tags)}",
                    task.CompletedOnUtc == null ? null : $"Done: {Format(task.CompletedOnUtc.Value)}",
                ];
                var html = new StringBuilder($"<li{(task.CompletedOnUtc == null ? "" : " class=\"checked\"")}>{Encode(task.Title)}");
                var text = string.Join(", ", details.Where(x => x != null));
                if (text != "")
                    _ = html.Append($"<br><span class=\"info\">{Encode(text)}</span>");
                if (!string.IsNullOrWhiteSpace(task.Description))
                    _ = html.Append($"<br><span class=\"lines\">{Encode(task.Description)}</span>");
                foreach (var noteId in task.NoteIds.Where(notePaths.ContainsKey))
                    _ = html.Append($"<br><a href=\"../{GetUrl(notePaths[noteId])}\">{Encode(titles[noteId])}</a>");
                return html.Append("</li>\n").ToString();
            }
        }
    }
}
