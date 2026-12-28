using ForeverNote.Core.Domain.Projects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// The weekly review
    /// </summary>
    public static class TaskReview
    {
        private const int DAYS = 7;

        /// <summary>
        /// Whether it is time for the next one. The first one comes when there are tasks for a week.
        /// </summary>
        /// <param name="tasks">The ones that can be done now</param>
        /// <param name="timeZone">Where the browser is</param>
        public static bool IsDue(DateTime? last, IList<ProjectTask> tasks, TimeZoneInfo timeZone)
        {
            if (tasks.Count == 0)
                return false;
            // By days, so it can be a bit earlier than the last time
            return TaskRepeat.GetDay(last ?? tasks.Min(x => x.CreatedOnUtc), timeZone).AddDays(DAYS) <= TaskRepeat.GetDay(DateTime.UtcNow, timeZone);
        }
    }
}
