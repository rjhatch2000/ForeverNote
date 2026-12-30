using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Tasks;

namespace ForeverNote.MVC.Models
{
    public class HomeViewModel
    {
        /// <summary>Null when there is none</summary>
        public Note? Scratchpad { get; set; }
        /// <summary>Tasks and unchecked items that are late or due today, wherever the browser is. Without the ones that wait.</summary>
        public TasksViewModel DueTasks { get; set; } = null!;
        public DailyTasksViewModel DailyTasks { get; set; } = null!;
        /// <summary>That were earned and not taken</summary>
        public int RewardCount { get; set; }
        /// <summary>It is time for the weekly review</summary>
        public bool IsReviewDue { get; set; }
        /// <summary>There are tasks that can be done now and have an effort, so they can be chosen by time</summary>
        public bool HasTasksForTime { get; set; }
        /// <summary>The tasks that wait on someone or something, also when they are due</summary>
        public IList<TaskRowViewModel> WaitingTasks { get; set; } = null!;
        /// <summary>Without the scratchpad</summary>
        public IList<Note> PinnedNotes { get; set; } = null!;
        public bool HasMorePinnedNotes { get; set; }
        /// <summary>Without the scratchpad and the pinned notes that are shown already</summary>
        public IList<Note> RecentNotes { get; set; } = null!;
        /// <summary>No notes at all, also not in the trash: the app is new</summary>
        public bool IsNew { get; set; }
        public IList<ScheduleTask> FailingTasks { get; set; } = null!;
        /// <summary>That the administrator has to approve</summary>
        public int WaitingAccountCount { get; set; }
    }
}
