using System;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// An item of a checklist in a note
    /// </summary>
    public class NoteTask
    {
        /// <summary>Its place among all checklist items of the note</summary>
        public int Index { get; set; }

        /// <summary>Without the items below it</summary>
        public string Text { get; set; }

        /// <summary>The items it is below, from the outside in, or empty</summary>
        public string Parents { get; set; }

        public bool IsDone { get; set; }

        /// <summary>The task of a project that this line stands for, or null. That task can be gone, or not linked to the note anymore.</summary>
        public string TaskId { get; set; }

        /// <summary>The day it has to be done, if any</summary>
        public DateOnly? DueOn { get; set; }

        /// <summary>How often it comes back, see <see cref="NoteBody.IsRepeat"/>, or null</summary>
        public string Repeat { get; set; }
    }
}
