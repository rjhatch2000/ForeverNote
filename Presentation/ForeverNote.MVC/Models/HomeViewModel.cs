using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Tasks;

namespace ForeverNote.MVC.Models
{
    public class HomeViewModel
    {
        public IList<Note> PinnedNotes { get; set; }
        public bool HasMorePinnedNotes { get; set; }
        /// <summary>Without the pinned notes that are shown already</summary>
        public IList<Note> RecentNotes { get; set; }
        public IList<ScheduleTask> FailingTasks { get; set; }
    }
}
