using ForeverNote.Core.Domain.Notes;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// Lets one save of a note happen at a time, and remembers which page saved it last.
    /// </summary>
    public class NoteEditTracker
    {
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();
        private readonly ConcurrentDictionary<string, (string? EditorId, int SaveNumber, string Version)> _saves = new();

        public async Task<IDisposable> Lock(string noteId)
        {
            var semaphore = _locks.GetOrAdd(noteId ?? "", _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            return new Releaser(semaphore);
        }

        /// <summary>
        /// A value that changes when something changes that can be edited on the note's page
        /// </summary>
        public static string GetVersion(Note note)
        {
            var values = JsonSerializer.SerializeToUtf8Bytes(new object[]
            {
                note.Title ?? "", WithoutTasksDone(note.Body ?? ""), note.BodyIsHtml, note.NotebookId ?? "", note.ShowOnHomePage, note.NoteTags,
            });
            return Convert.ToHexString(SHA256.HashData(values), 0, 16);
        }

        // Whether the lines that became tasks are done isn't up to the page: a save corrects them, see LinkedTasks
        private static string WithoutTasksDone(string body)
        {
            return Regex.Replace(body, "<li [^>]*data-task=[^>]*>", x => x.Value.Replace(" class=\"checked\"", ""));
        }

        /// <summary>
        /// Whether the note was changed elsewhere since the page loaded or saved it. A page that is being closed
        /// can save before it got the answer to its previous save, so then it doesn't know the version yet.
        /// </summary>
        public bool IsChangedElsewhere(Note note, string? version, string? editorId)
        {
            var current = GetVersion(note);
            return current != version &&
                !(IsLastSavedBy(note.Id, editorId, out var save) && save.Version == current);
        }

        /// <summary>
        /// Whether a later save of the same page was already done
        /// </summary>
        public bool IsOutdated(Note note, string? editorId, int saveNumber)
        {
            return IsLastSavedBy(note.Id, editorId, out var save) && save.SaveNumber > saveNumber;
        }

        public void Saved(Note note, string? editorId, int saveNumber)
        {
            _saves[note.Id] = (editorId, saveNumber, GetVersion(note));
        }

        private bool IsLastSavedBy(string noteId, string? editorId, out (string? EditorId, int SaveNumber, string Version) save)
        {
            return _saves.TryGetValue(noteId, out save) && !string.IsNullOrEmpty(editorId) && save.EditorId == editorId;
        }

        private sealed class Releaser : IDisposable
        {
            private readonly SemaphoreSlim _semaphore;

            public Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;

            public void Dispose() => _semaphore.Release();
        }
    }
}
