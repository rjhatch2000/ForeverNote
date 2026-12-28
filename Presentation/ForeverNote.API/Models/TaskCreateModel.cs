namespace ForeverNote.API.Models
{
    /// <summary>
    /// A task to add. Only the title is needed.
    /// </summary>
    public class TaskCreateModel
    {
        public string? Title { get; set; }

        public string? Description { get; set; }

        /// <summary>Empty for none</summary>
        public string? ProjectId { get; set; }

        /// <summary>The name, like Next, or empty for none</summary>
        public string? Priority { get; set; }

        /// <summary>The name, like XS, or empty for none</summary>
        public string? Effort { get; set; }

        /// <summary>Like 2026-12-31, or empty for none</summary>
        public string? DueOn { get; set; }

        public bool IsToDo { get; set; }

        /// <summary>The note that explains it, or empty for none</summary>
        public string? NoteId { get; set; }
    }
}
