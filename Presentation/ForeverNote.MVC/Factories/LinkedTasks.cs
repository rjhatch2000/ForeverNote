using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// Keeps the lines of checklists that became tasks the same as those tasks: only the task knows whether it is done
    /// </summary>
    public class LinkedTasks
    {
        private readonly INoteService _noteService;
        private readonly ProjectService _projectService;
        private readonly NoteEditTracker _noteEditTracker;

        public LinkedTasks(INoteService noteService, ProjectService projectService, NoteEditTracker noteEditTracker)
        {
            _noteService = noteService;
            _projectService = projectService;
            _noteEditTracker = noteEditTracker;
        }

        /// <summary>
        /// Corrects the lines in a note that is about to be saved
        /// </summary>
        /// <returns>Whether something changed</returns>
        public async Task<bool> Correct(Note note)
        {
            return note.Body?.Contains("data-task") == true &&
                NoteBody.SetLinkedTasksDone(note, (await _projectService.GetTasksOfNote(note.Id)).ToDictionary(x => x.Id, x => x.CompletedOnUtc != null));
        }

        /// <summary>
        /// Opens the repeating tasks again that have rested long enough
        /// </summary>
        public async Task Wake()
        {
            foreach (var task in await _projectService.WakeTasks())
                _ = await Update(task);
        }

        /// <summary>
        /// Changes the lines in all notes of a task, after it was saved
        /// </summary>
        /// <param name="openNoteId">The note that is open in the browser, if any</param>
        /// <returns>The version that this note has now, see <see cref="NoteEditTracker.GetVersion"/>, or null when it isn't one of the task</returns>
        public async Task<string?> Update(ProjectTask task, string? openNoteId = null)
        {
            string? version = null;
            foreach (var noteId in task.NoteIds)
            {
                using var _ = await _noteEditTracker.Lock(noteId);

                // Also when it is in the trash: it can come back
                var note = await _noteService.GetNoteById(noteId, fromDB: true);
                if (note == null)
                    continue;
                if (await Correct(note))
                {
                    // Nobody wrote in the note, so it keeps its place in the lists
                    await _noteService.UpdateNoteAsync(note, updateUpdatedOnField: false);
                    note = await _noteService.GetNoteById(noteId, fromDB: true);
                }
                if (noteId == openNoteId)
                    version = NoteEditTracker.GetVersion(note);
            }
            return version;
        }
    }
}
