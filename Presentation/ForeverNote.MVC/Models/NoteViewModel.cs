using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class NoteViewModel
    {
        public Notebook? Notebook { get; set; }
        public IList<SelectListItem> AvailableNotebooks { get; set; } = null!;
        public NoteCardsViewModel? Cards { get; set; }
        public Note Note { get; set; } = null!;
        /// <summary>The notebook of the note and the ones it is in, from the top level down</summary>
        public IList<Notebook> NotebookPath { get; set; } = null!;
        /// <summary>When the note was opened before now</summary>
        public DateTime LastViewedOn { get; set; }
        /// <summary>The tags from the form, separated by commas. Empty removes them all; null means there was no field.</summary>
        [DisplayFormat(ConvertEmptyStringToNull = false)]
        public string? Tags { get; set; }

        /// <summary>What the page last loaded or saved, see <see cref="NoteEditTracker"/></summary>
        public string? Version { get; set; }
        /// <summary>Identifies the page that is open in the browser</summary>
        public string? EditorId { get; set; }
        /// <summary>Counts the times the page saved</summary>
        public int SaveNumber { get; set; }
    }
}
