using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Models
{
    /// <summary>
    /// A note with the checklist items that aren't checked
    /// </summary>
    public class NoteTasksViewModel
    {
        public Note Note { get; set; } = null!;
        public string? NotebookName { get; set; }
        public IList<NoteTask> Tasks { get; set; } = null!;
    }
}
