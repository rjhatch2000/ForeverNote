using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using Microsoft.AspNetCore.Html;
using System.Text.RegularExpressions;

namespace ForeverNote.MVC.Models
{
    public class NoteSearchViewModel
    {
        private const int SNIPPET_LENGTH = 240;
        private const int SNIPPET_LEAD = 60;

        public string? Search { get; set; }
        public IList<string> Terms { get; set; } = null!;
        /// <summary>The ones with all of the terms in their name or description</summary>
        public IList<Notebook> Notebooks { get; set; } = [];
        /// <summary>The ones with all of the terms in their name or description</summary>
        public IList<Project> Projects { get; set; } = [];
        /// <summary>The ones with all of the terms in their title or description, also when they are done</summary>
        public IList<ProjectTask> Tasks { get; set; } = [];
        public IList<Note> Notes { get; set; } = null!;
        /// <summary>The number of notes in all of the results</summary>
        public int Total { get; set; }
        /// <summary>Null when these are the last ones</summary>
        public MoreNotesViewModel? More { get; set; }
        /// <summary>The ones with a search term in their title, by note id</summary>
        public ILookup<string, string> Recordings { get; set; } = null!;
        /// <summary>The names of the files with a search term in it, by note id</summary>
        public ILookup<string, string> Files { get; set; } = null!;
        /// <summary>By notebook id</summary>
        public IDictionary<string, string> NotebookPaths { get; set; } = null!;

        /// <summary>
        /// Like "2 notes, 1 notebook and 1 task"
        /// </summary>
        public string Found
        {
            get
            {
                var parts = new[] { (Count: Total, Name: "note"), (Count: Notebooks.Count, Name: "notebook"), (Count: Projects.Count, Name: "project"), (Count: Tasks.Count, Name: "task") }
                    .Where((x, i) => i == 0 || x.Count > 0)
                    .Select(x => $"{x.Count} {x.Name}{(x.Count == 1 ? "" : "s")}")
                    .ToList();
                return parts.Count == 1 ? parts[0] : string.Join(", ", parts.SkipLast(1)) + " and " + parts[^1];
            }
        }

        /// <summary>
        /// The titles of the images with a search term in it
        /// </summary>
        public IEnumerable<string> GetImages(Note note)
        {
            return note.NotePictures.Select(x => x.TitleAttribute).Where(x => x != null && Terms.Any(term => x.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>
        /// The text with the search terms marked
        /// </summary>
        public IHtmlContent Highlight(string text)
        {
            var html = new HtmlContentBuilder();
            // The capture group makes every second part a match
            var parts = Regex.Split(text ?? "", $"({TermsPattern})", RegexOptions.IgnoreCase);
            for (var i = 0; i < parts.Length; i++)
            {
                if (i % 2 == 0)
                    html.Append(parts[i]);
                else
                    html.AppendHtml("<mark class=\"p-0\">").Append(parts[i]).AppendHtml("</mark>");
            }
            return html;
        }

        /// <summary>
        /// The part of the note's text around the first search term
        /// </summary>
        public string GetSnippet(Note note)
        {
            var text = Regex.Replace(note.BodyText ?? note.Body ?? "", @"\s+", " ").Trim();
            var match = Regex.Match(text, TermsPattern, RegexOptions.IgnoreCase);

            var start = match.Success ? Math.Max(0, match.Index - SNIPPET_LEAD) : 0;
            var end = Math.Min(text.Length, start + SNIPPET_LENGTH);
            // Don't cut an emoji in half
            if (start > 0 && char.IsLowSurrogate(text[start])) start--;
            if (end < text.Length && char.IsLowSurrogate(text[end])) end--;

            return (start > 0 ? "…" : "") + text[start..end] + (end < text.Length ? "…" : "");
        }

        // The longest first, so "notebook" is marked whole when searching for "note notebook"
        private string TermsPattern => string.Join('|', Terms.OrderByDescending(x => x.Length).Select(Regex.Escape));
    }
}
