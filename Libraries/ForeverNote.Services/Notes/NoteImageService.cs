using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notes;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    public class NoteImageService : INoteImageService
    {
        private readonly INoteService _noteService;
        private readonly IRepository<Note> _noteRepository;
        private readonly IRepository<Picture> _pictureRepository;

        public NoteImageService(
            INoteService noteService,
            IRepository<Note> noteRepository,
            IRepository<Picture> pictureRepository
        )
        {
            _noteService = noteService;
            _noteRepository = noteRepository;
            _pictureRepository = pictureRepository;
        }

        public async Task<bool> AddImage(Note note, byte[] content, string fileName)
        {
            var mimeType = GetMimeType(content);
            if (mimeType == null)
                return false;

            var picture = await _pictureRepository.InsertAsync(new Picture
            {
                PictureBinary = content,
                MimeType = mimeType,
                TitleAttribute = fileName,
                ObjectId = note.Id,
            });
            await SetUpdated(note);
            await _noteService.InsertNotePicture(new NotePicture
            {
                NoteId = note.Id,
                PictureId = picture.Id,
                MimeType = mimeType,
                TitleAttribute = fileName,
            }, note.Id);

            return true;
        }

        public async Task<Picture> GetImage(Note note, string pictureId)
        {
            return note.NotePictures.Any(x => x.PictureId == pictureId)
                ? await _pictureRepository.GetByIdAsync(pictureId)
                : null;
        }

        public async Task RemoveImage(Note note, string pictureId)
        {
            var notePicture = note.NotePictures.FirstOrDefault(x => x.PictureId == pictureId);
            if (notePicture == null)
                return;

            await SetUpdated(note);
            await _noteService.DeleteNotePicture(notePicture, note.Id);
            await _pictureRepository.DeleteManyAsync(x => x.Id == pictureId);
        }

        private Task SetUpdated(Note note)
        {
            return _noteRepository.UpdateField(note.Id, x => x.UpdatedOnUtc, DateTime.UtcNow);
        }

        /// <summary>
        /// Looks at the content, because the name and type that the browser sends can be anything
        /// </summary>
        private static string GetMimeType(ReadOnlySpan<byte> content)
        {
            if (content.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
                return "image/jpeg";
            if (content.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
                return "image/png";
            if (content.StartsWith("GIF87a"u8) || content.StartsWith("GIF89a"u8))
                return "image/gif";
            if (content.Length > 12 && content.StartsWith("RIFF"u8) && content[8..].StartsWith("WEBP"u8))
                return "image/webp";
            return null;
        }
    }
}
