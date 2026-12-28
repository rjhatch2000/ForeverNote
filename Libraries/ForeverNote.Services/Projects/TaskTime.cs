using ForeverNote.Core.Domain.Projects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// Which tasks fit in the time that someone has
    /// </summary>
    public static class TaskTime
    {
        /// <summary>
        /// How long a task of this size can take, or null when that isn't known
        /// </summary>
        public static int? GetMinutes(TaskEffort effort) => effort switch
        {
            TaskEffort.XXS => 5,
            TaskEffort.XS => 15,
            TaskEffort.S => 30,
            TaskEffort.M => 60,
            TaskEffort.L => 120,
            TaskEffort.XL => 240,
            TaskEffort.XXL => 480,
            _ => null,
        };

        /// <summary>
        /// The tasks that fit: first what is late or for today, then the most important ones, then the ones that fill the time best
        /// </summary>
        public static IEnumerable<ProjectTask> Fit(IEnumerable<ProjectTask> tasks, IList<Project> projects, int minutes, DateOnly today)
        {
            var projectsById = projects.ToDictionary(x => x.Id);
            // The rest is in the order of the other lists
            return ProjectService.Sort(tasks.Where(x => GetMinutes(x.Effort) <= minutes))
                // A daily task is for today too
                .OrderBy(x => !(x.DueOn <= today || TaskRepeat.IsDaily(x.Repeat)))
                .ThenBy(x => ProjectService.Rank(ProjectService.GetPriority(x, projectsById.GetValueOrDefault(x.ProjectId ?? ""))))
                .ThenByDescending(x => x.Effort);
        }
    }
}
