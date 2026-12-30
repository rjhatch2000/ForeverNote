using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Used by note-files.js. The changes are saved right away, apart from the text of the note.
    /// </summary>
    [Authorize]
    [Route("notes/files/{noteId}")]
    public class NoteFilesController : Controller
    {
        private const long MAX_BYTES = NoteFileService.MAX_MEGABYTES * 1024L * 1024;

        private readonly INoteFileService _noteFileService;
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;

        public NoteFilesController(INoteFileService noteFileService, INoteService noteService, NoteEditTracker noteEditTracker)
        {
            _noteFileService = noteFileService;
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
        }

        /// <param name="open">Whether the browser shows or plays it. It downloads the types for which that isn't safe.</param>
        [HttpGet("{fileId}")]
        public async Task<IActionResult> Get(string noteId, string fileId, bool open)
        {
            // Also of a note in the trash
            var file = await _noteFileService.GetFile(noteId, fileId);
            var content = file == null ? null : await _noteFileService.Open(file);
            if (file == null || content == null)
                return NotFound();

            var mimeType = open ? NoteFileType.GetMimeType(file.Name) : NoteFileType.DOWNLOAD;
            var disposition = new ContentDispositionHeaderValue(mimeType == NoteFileType.DOWNLOAD ? "attachment" : "inline");
            disposition.SetHttpFileName(file.Name);
            Response.Headers.ContentDisposition = disposition.ToString();
            // The browser has to ask every time, so it doesn't open files after signing out
            Response.Headers.CacheControl = "private, no-cache";
            Response.Headers.XContentTypeOptions = "nosniff";
            // In parts, that is how a browser jumps to another moment
            return File(content, mimeType, lastModified: null, entityTag: new EntityTagHeaderValue($"\"{file.Id}\""), enableRangeProcessing: true);
        }

        [HttpPost("")]
        [RequestSizeLimit(MAX_BYTES + 1024 * 1024)]
        public async Task<IActionResult> Add(string noteId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("The file is empty.");
            if (file.Length > MAX_BYTES)
                return BadRequest($"The file is larger than {NoteFileService.MAX_MEGABYTES} MB.");

            var content = new byte[file.Length];
            await using (var stream = file.OpenReadStream())
                await stream.ReadExactlyAsync(content);

            // So the note isn't deleted in the meantime
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");
            await _noteFileService.AddFile(note, content, file.FileName);

            return PartialView("_NoteFileList", note);
        }

        [HttpPost("{fileId}/remove")]
        public async Task<IActionResult> Remove(string noteId, string fileId)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");

            await _noteFileService.RemoveFile(note, fileId);

            return PartialView("_NoteFileList", note);
        }

        private Task<Note> GetNote(string noteId)
        {
            return _noteService.GetNoteById(noteId, fromDB: true);
        }
    }
}
