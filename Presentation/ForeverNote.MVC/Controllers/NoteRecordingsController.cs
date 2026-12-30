using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Used by note-recordings.js. The changes are saved right away, apart from the text of the note.
    /// </summary>
    [Authorize]
    [Route("notes/recordings/{noteId}")]
    public class NoteRecordingsController : Controller
    {
        private const long MAX_BYTES = NoteRecordingService.MAX_MEGABYTES * 1024L * 1024;

        private readonly INoteRecordingService _noteRecordingService;
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;

        public NoteRecordingsController(INoteRecordingService noteRecordingService, INoteService noteService, NoteEditTracker noteEditTracker)
        {
            _noteRecordingService = noteRecordingService;
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
        }

        [HttpGet("{recordingId}")]
        public async Task<IActionResult> Recording(string noteId, string recordingId)
        {
            // Also of a note in the trash
            var recording = await _noteRecordingService.GetRecording(noteId, recordingId);
            var content = recording == null ? null : await _noteRecordingService.Open(recording);
            if (recording == null || content == null)
                return NotFound();

            // The browser has to ask every time, so it doesn't play recordings after signing out
            Response.Headers.CacheControl = "private, no-cache";
            Response.Headers.XContentTypeOptions = "nosniff";
            // In parts, that is how a browser jumps to another moment. Safari doesn't play it at all without that.
            return File(content, recording.MimeType, lastModified: null,
                entityTag: new EntityTagHeaderValue($"\"{recording.Id}\""), enableRangeProcessing: true);
        }

        [HttpPost("")]
        [RequestSizeLimit(MAX_BYTES + 1024 * 1024)]
        public async Task<IActionResult> Add(string noteId, IFormFile file, string title, int duration)
        {
            if (file == null || file.Length == 0)
                return BadRequest("The recording is empty.");
            if (file.Length > MAX_BYTES)
                return BadRequest($"The recording is larger than {NoteRecordingService.MAX_MEGABYTES} MB.");

            using var content = new MemoryStream((int)file.Length);
            await file.CopyToAsync(content);

            // So the note isn't deleted in the meantime
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");
            if (!await _noteRecordingService.AddRecording(note, content.ToArray(), title, duration))
                return BadRequest("This isn't a recording that can be played.");

            return PartialView("_NoteRecordingList", note);
        }

        [HttpPost("{recordingId}/update")]
        public async Task<IActionResult> Update(string noteId, string recordingId, string title)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");

            return await _noteRecordingService.RenameRecording(note, recordingId, title)
                ? NoContent()
                : NotFound("This recording was removed.");
        }

        [HttpPost("{recordingId}/remove")]
        public async Task<IActionResult> Remove(string noteId, string recordingId)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");

            await _noteRecordingService.RemoveRecording(note, recordingId);

            return PartialView("_NoteRecordingList", note);
        }

        private Task<Note> GetNote(string noteId)
        {
            return _noteService.GetNoteById(noteId, fromDB: true);
        }
    }
}
