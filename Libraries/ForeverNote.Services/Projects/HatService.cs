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
    /// Draws tasks at random
    /// </summary>
    public class HatService
    {
        private readonly IRepository<Hat> _hatRepository;
        private readonly ProjectService _projectService;

        public HatService(IRepository<Hat> hatRepository, ProjectService projectService)
        {
            _hatRepository = hatRepository;
            _projectService = projectService;
        }

        public async Task<IList<Hat>> GetHats()
        {
            return (await _hatRepository.Table.ToListAsync()).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Id).ToList();
        }

        public async Task<Hat> GetHat(string id) => await _hatRepository.Table.FirstOrDefaultAsync(x => x.Id == id);

        /// <summary>
        /// The hat that was used last. There is always one.
        /// </summary>
        public async Task<Hat> GetLastHat()
        {
            return await _hatRepository.Table.OrderByDescending(x => x.UpdatedOnUtc).FirstOrDefaultAsync()
                ?? await _hatRepository.InsertAsync(new Hat { Name = "Everything" });
        }

        public async Task SaveHat(Hat hat)
        {
            hat.UpdatedOnUtc = DateTime.UtcNow;
            _ = await _hatRepository.Table.AnyAsync(x => x.Id == hat.Id)
                ? await _hatRepository.UpdateAsync(hat)
                : await _hatRepository.InsertAsync(hat);
        }

        public Task DeleteHat(string id) => _hatRepository.DeleteManyAsync(x => x.Id == id);

        /// <summary>
        /// All tasks that can be done now
        /// </summary>
        /// <param name="today">Where the browser is, for the daily tasks</param>
        public Task<IList<ProjectTask>> GetTasks(DateOnly today) => GetTasks(new Hat(), today);

        /// <summary>
        /// The tasks in a hat: what can be done now
        /// </summary>
        /// <param name="today">Where the browser is, for the daily tasks</param>
        public async Task<IList<ProjectTask>> GetTasks(Hat hat, DateOnly today)
        {
            var projects = await GetProjects();
            return (await _projectService.GetOpenTasks())
                .Concat((await _projectService.GetDailyTasks()).Where(x => x.CompletedOnUtc == null && TaskRepeat.IsOn(x.Repeat, today.DayOfWeek)))
                .Where(x => !x.IsWaitingOn && IsIn(hat, x, projects)).ToList();
        }

        /// <summary>
        /// The tasks that would be in it, but were done not long ago. The first one that comes back is the first.
        /// </summary>
        public async Task<IList<ProjectTask>> GetRestingTasks(Hat hat)
        {
            var projects = await GetProjects();
            return (await _projectService.GetTasks())
                .Where(x => x.ReadyOnUtc != null && !x.IsWaitingOn && IsIn(hat, x, projects))
                .Where(x => !projects.TryGetValue(x.ProjectId ?? "", out var project) || project.IsActive)
                .OrderBy(x => x.ReadyOnUtc)
                .ToList();
        }

        private async Task<Dictionary<string, Project>> GetProjects() => (await _projectService.GetProjects()).ToDictionary(x => x.Id);

        private static bool IsIn(Hat hat, ProjectTask task, Dictionary<string, Project> projects)
        {
            var project = projects.GetValueOrDefault(task.ProjectId ?? "");
            var priority = ProjectService.GetPriority(task, project);
            var isReward = RewardService.IsReward(task, project);
            return (hat.ProjectIds.Count == 0 || (project == null ? hat.ProjectIds.Contains("") : hat.ProjectIds.Any(project.IsPartOf))) &&
                (hat.Priorities.Count == 0 || hat.Priorities.Contains((int)priority)) &&
                (hat.Efforts.Count == 0 || hat.Efforts.Contains((int)task.Effort)) &&
                (hat.IsToDo == null || hat.IsToDo == task.IsToDo) &&
                (hat.IsReward == null || hat.IsReward == isReward) &&
                (hat.IsRepeating == null || hat.IsRepeating == (task.Repeat != null));
        }

        /// <summary>
        /// Draws a task, or none when the hat is empty
        /// </summary>
        /// <param name="today">Where the browser is, for the daily tasks</param>
        /// <param name="isSkip">Not the one that was drawn before, if there is another one</param>
        public async Task Draw(Hat hat, DateOnly today, bool isSkip = false)
        {
            var ids = (await GetTasks(hat, today)).Select(x => x.Id).ToList();
            var skipped = hat.SkippedTaskIds.Where(ids.Contains).ToHashSet();
            if (isSkip && hat.TaskId != null && ids.Contains(hat.TaskId))
                _ = skipped.Add(hat.TaskId);
            if (skipped.Count == ids.Count)
            {
                // All of them had a turn, so start over
                skipped.Clear();
                if (isSkip && ids.Count > 1)
                    _ = skipped.Add(hat.TaskId);
            }

            var left = ids.Where(x => !skipped.Contains(x)).ToList();
            hat.TaskId = left.Count == 0 ? null : left[Random.Shared.Next(left.Count)];
            hat.SkippedTaskIds = skipped.ToList();
            await SaveHat(hat);
        }
    }
}
