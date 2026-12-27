using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Used by note-images.js. The changes are saved right away, apart from the text of the note.
    /// </summary>
    [Authorize]
    [Route("notes/images/{noteId}")]
    public class NoteImagesController : Controller
    {
        // Also in note-images.js
        private const int MAX_MEGABYTES = 20;

        private readonly INoteImageService _noteImageService;
        private readonly INoteService _noteService;

        public NoteImagesController(INoteImageService noteImageService, INoteService noteService)
        {
            _noteImageService = noteImageService;
            _noteService = noteService;
        }

        [HttpGet("{pictureId}")]
        public async Task<IActionResult> Image(string noteId, string pictureId)
        {
            // The page of a note in the trash shows its images too
            var note = await GetNote(noteId);
            var picture = note == null ? null : await _noteImageService.GetImage(note, pictureId);
            if (picture?.PictureBinary == null)
                return NotFound();

            // The browser has to ask every time, so it doesn't show images after signing out
            Response.Headers.CacheControl = "private, no-cache";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(picture.PictureBinary, picture.MimeType, lastModified: null, entityTag: new EntityTagHeaderValue($"\"{picture.Id}\""));
        }

        [HttpPost("")]
        [RequestSizeLimit((MAX_MEGABYTES + 1) * 1024 * 1024)]
        public async Task<IActionResult> Add(string noteId, IFormFile file)
        {
            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");
            if (file == null || file.Length == 0)
                return BadRequest("The file is empty.");
            if (file.Length > MAX_MEGABYTES * 1024 * 1024)
                return BadRequest($"The file is larger than {MAX_MEGABYTES} MB.");

            using var content = new MemoryStream((int)file.Length);
            await file.CopyToAsync(content);
            if (!await _noteImageService.AddImage(note, content.ToArray(), Path.GetFileName(file.FileName)))
                return BadRequest("Only JPEG, PNG, GIF and WebP images can be added.");

            return await List(noteId);
        }

        [HttpPost("{pictureId}/remove")]
        public async Task<IActionResult> Remove(string noteId, string pictureId)
        {
            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");

            await _noteImageService.RemoveImage(note, pictureId);

            return await List(noteId);
        }

        private async Task<IActionResult> List(string noteId)
        {
            return PartialView("_NoteImageList", await GetNote(noteId));
        }

        // Not from the cache: a page loads all of its images at once, and those requests could put
        // the old note back in the cache while another request is changing it
        private Task<Note> GetNote(string noteId)
        {
            return _noteService.GetNoteById(noteId, fromDB: true);
        }
    }
}
