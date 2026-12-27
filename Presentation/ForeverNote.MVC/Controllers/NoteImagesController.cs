using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Used by note-images.js and note-image-viewer.js. The changes are saved right away, apart from the text of the note.
    /// </summary>
    [Authorize]
    [Route("notes/images/{noteId}")]
    public class NoteImagesController : Controller
    {
        private readonly INoteImageService _noteImageService;
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;
        private readonly NoteAppSettings _noteAppSettings;

        public NoteImagesController(INoteImageService noteImageService, INoteService noteService, NoteEditTracker noteEditTracker, NoteAppSettings noteAppSettings)
        {
            _noteImageService = noteImageService;
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
            _noteAppSettings = noteAppSettings;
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
        [RequestSizeLimit((SettingsViewModel.MAX_IMAGE_MEGABYTES + 1) * 1024 * 1024)]
        public async Task<IActionResult> Add(string noteId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("The file is empty.");
            if (file.Length > _noteAppSettings.MaxImageMegabytes * 1024L * 1024)
                return BadRequest($"The file is larger than {_noteAppSettings.MaxImageMegabytes} MB.");

            using var content = new MemoryStream((int)file.Length);
            await file.CopyToAsync(content);

            // The images are stored as one list, so two changes at once could lose one of them
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");
            if (!await _noteImageService.AddImage(note, content.ToArray(), Path.GetFileName(file.FileName)))
                return BadRequest("Only JPEG, PNG, GIF and WebP images can be added.");

            return await List(noteId);
        }

        [HttpPost("{pictureId}/update")]
        public async Task<IActionResult> Update(string noteId, string pictureId, string title, string description)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            if (await GetNote(noteId) is not { IsDeleted: false } note)
                return NotFound("This note doesn't exist anymore.");

            return await _noteImageService.UpdateImage(note, pictureId, title, description)
                ? NoContent()
                : NotFound("This image was removed.");
        }

        [HttpPost("{pictureId}/remove")]
        public async Task<IActionResult> Remove(string noteId, string pictureId)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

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
