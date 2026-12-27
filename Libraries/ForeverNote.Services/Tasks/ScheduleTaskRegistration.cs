using System;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// A task that was added with AddScheduleTask
    /// </summary>
    /// <param name="TaskType">Type that implements <see cref="IScheduleTask"/></param>
    /// <param name="Name">Name for a task that isn't in the database yet</param>
    /// <param name="TimeInterval">Minutes between runs for a task that isn't in the database yet</param>
    public record ScheduleTaskRegistration(Type TaskType, string Name, int TimeInterval)
    {
        /// <summary>
        /// Value of <see cref="Core.Domain.Tasks.ScheduleTask.Type"/>
        /// </summary>
        public string TypeName => $"{TaskType.FullName}, {TaskType.Assembly.GetName().Name}";
    }
}
