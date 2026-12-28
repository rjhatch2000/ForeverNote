using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Tasks;

namespace ForeverNote.MVC.Models
{
    public class HomeViewModel
    {
        /// <summary>Null when there is none</summary>
        public Note Scratchpad { get; set; }
        /// <summary>Unchecked items that are late or due today, wherever the browser is</summary>
        public IList<NoteTasksViewModel> DueTasks { get; set; }
        /// <summary>Without the scratchpad</summary>
        public IList<Note> PinnedNotes { get; set; }
        public bool HasMorePinnedNotes { get; set; }
        /// <summary>Without the scratchpad and the pinned notes that are shown already</summary>
        public IList<Note> RecentNotes { get; set; }
        /// <summary>No notes at all, also not in the trash: the app is new</summary>
        public bool IsNew { get; set; }
        public IList<ScheduleTask> FailingTasks { get; set; }
    }
}
