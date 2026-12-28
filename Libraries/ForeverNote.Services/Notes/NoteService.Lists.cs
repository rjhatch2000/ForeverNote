using ForeverNote.Core.Domain.Notes;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    public partial class NoteService
    {
        public const int PAGE_SIZE = 20;

        public virtual async Task<NotePage> GetPage(NoteList list, IEnumerable<string> loadedIds = null, string includedId = null)
        {
            var ids = await GetIds(list);
            var loaded = loadedIds?.ToHashSet() ?? new HashSet<string>();
            var left = ids.Where(x => !loaded.Contains(x)).ToList();
            // Whole pages, up to the one with that note
            var count = (Math.Max(0, left.IndexOf(includedId)) / PAGE_SIZE + 1) * PAGE_SIZE;
            var pageIds = left.Take(count).ToList();

            var notes = (await _noteRepository.Table.Where(x => pageIds.Contains(x.Id)).ToListAsync()).ToDictionary(x => x.Id);
            return new NotePage(
                // One can be deleted since
                pageIds.Where(notes.ContainsKey).Select(x => notes[x]).ToList(),
                ids.Count,
                left.Count > count);
        }

        private async Task<List<string>> GetIds(NoteList list)
        {
            var notes = _noteRepository.Table.Where(x => x.IsDeleted == (list.Kind == NoteListKind.Trash));
            switch (list.Kind)
            {
                case NoteListKind.Recent:
                    notes = SortRecent(notes);
                    break;
                case NoteListKind.Trash:
                    // Moving a note to the trash counts as a change
                    notes = notes.Sort(eNoteOrderBy.UpdatedDateDescending);
                    break;
                case NoteListKind.Search:
                    return await SearchIds(notes, NoteSearchTerms.Parse(list.Value));
                case NoteListKind.Notebook:
                    var notebookIds = await GetNotebookIds(list.Value, list.IsRecursive);
                    notes = notes.Where(x => notebookIds.Contains(x.NotebookId)).Sort(list.OrderBy);
                    break;
                case NoteListKind.Pinned:
                    notes = notes.Where(x => x.ShowOnHomePage).Sort(list.OrderBy);
                    break;
                case NoteListKind.Tag:
                    // Postgres text can't contain \0
                    var lowerTag = (list.Value ?? "").Replace("\0", "").ToLowerInvariant();
                    notes = notes.Where(x => x.NoteTags.Any(tag => tag.ToLower() == lowerTag)).Sort(list.OrderBy);
                    break;
                default:
                    notes = notes.Sort(list.OrderBy);
                    break;
            }
            return await notes.Select(x => x.Id).ToListAsync();
        }

        private static IQueryable<Note> SortRecent(IQueryable<Note> notes)
        {
            return notes.OrderByDescending(x => x.LastViewedOn > x.UpdatedOnUtc ? x.LastViewedOn : x.UpdatedOnUtc).ThenBy(x => x.Id);
        }

        private async Task<List<string>> GetNotebookIds(string notebookId, bool isRecursive)
        {
            var ids = isRecursive
                ? (await _notebookService.GetAllNotebooksByParentNotebookId(notebookId, includeAllLevels: true)).Select(x => x.Id).ToList()
                : new List<string>();
            ids.Add(notebookId);
            return ids;
        }

        /// <summary>
        /// The notes that contain all of the terms in their title, text or tags, or in the title of an image, recording or file.
        /// The ones with all of the terms in their title come first, then the ones that were changed last.
        /// </summary>
        private async Task<List<string>> SearchIds(IQueryable<Note> notes, IList<string> terms)
        {
            if (terms.Count == 0)
                return new List<string>();

            foreach (var term in terms)
            {
                var lowerTerm = term.ToLowerInvariant();
                notes = notes.Where(n => n.Title.ToLower().Contains(lowerTerm)
                    || (n.BodyText ?? n.Body).ToLower().Contains(lowerTerm)
                    || n.NoteTags.Any(t => t.ToLower().Contains(lowerTerm))
                    || _pictureRepository.Table.Any(p => p.ObjectId == n.Id && p.TitleAttribute.ToLower().Contains(lowerTerm))
                    || _recordingRepository.Table.Any(r => r.NoteId == n.Id && r.Title.ToLower().Contains(lowerTerm))
                    || _fileRepository.Table.Any(f => f.NoteId == n.Id && f.Name.ToLower().Contains(lowerTerm)));
            }

            return (await notes.Select(x => new { x.Id, x.Title, x.UpdatedOnUtc }).ToListAsync())
                .OrderByDescending(x => terms.All(term => x.Title?.Contains(term, StringComparison.OrdinalIgnoreCase) == true))
                .ThenByDescending(x => x.UpdatedOnUtc)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .ToList();
        }
    }
}
