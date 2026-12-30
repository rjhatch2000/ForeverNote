using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Tasks;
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
        private readonly ContentStore _contentStore;

        public NoteImageService(
            INoteService noteService,
            IRepository<Note> noteRepository,
            IRepository<Picture> pictureRepository,
            ContentStore contentStore
        )
        {
            _noteService = noteService;
            _noteRepository = noteRepository;
            _pictureRepository = pictureRepository;
            _contentStore = contentStore;
        }

        public async Task<bool> AddImage(Note note, byte[] content, string fileName)
        {
            var notePicture = await StoreImage(note.Id, content, fileName);
            if (notePicture == null)
                return false;

            await SetUpdated(note);
            await _noteService.InsertNotePicture(notePicture, note.Id);

            return true;
        }

        public async Task<bool> AddImageToNewNote(Note note, byte[] content, string title, string description)
        {
            var notePicture = await StoreImage(note.Id, content, title, description);
            if (notePicture == null)
                return false;

            note.NotePictures.Add(notePicture);

            return true;
        }

        private async Task<NotePicture> StoreImage(string noteId, byte[] content, string title, string description = null)
        {
            var mimeType = GetMimeType(content);
            if (mimeType == null)
                return null;

            var picture = new Picture
            {
                MimeType = mimeType,
                TitleAttribute = title,
                AltAttribute = description,
                ObjectId = noteId,
                Size = content.Length,
            };
            picture.PictureBinary = await _contentStore.Add(picture.Id, content);
            _ = await _pictureRepository.InsertAsync(picture);
            return new NotePicture
            {
                NoteId = noteId,
                PictureId = picture.Id,
                MimeType = mimeType,
                TitleAttribute = title,
                AltAttribute = description,
            };
        }

        public async Task<Picture> GetImage(Note note, string pictureId)
        {
            var picture = note.NotePictures.Any(x => x.PictureId == pictureId)
                ? await _pictureRepository.GetByIdAsync(pictureId)
                : null;
            if (picture != null)
                picture.PictureBinary = await _contentStore.Read(picture.Id, picture.PictureBinary);
            return picture;
        }

        public async Task<bool> UpdateImage(Note note, string pictureId, string title, string description)
        {
            var notePicture = note.NotePictures.FirstOrDefault(x => x.PictureId == pictureId);
            if (notePicture == null)
                return false;

            title = title?.Trim() ?? "";
            description = description?.Trim() ?? "";
            if (title == (notePicture.TitleAttribute ?? "") && description == (notePicture.AltAttribute ?? ""))
                return true;

            await SetUpdated(note);
            notePicture.TitleAttribute = title;
            notePicture.AltAttribute = description;
            await _noteService.UpdateNotePicture(notePicture, note.Id);
            await _pictureRepository.UpdateField(pictureId, x => x.TitleAttribute, title);
            await _pictureRepository.UpdateField(pictureId, x => x.AltAttribute, description);

            return true;
        }

        public async Task RemoveImage(Note note, string pictureId)
        {
            var notePicture = note.NotePictures.FirstOrDefault(x => x.PictureId == pictureId);
            if (notePicture == null)
                return;

            await SetUpdated(note);
            await _noteService.DeleteNotePicture(notePicture, note.Id);
            await _pictureRepository.DeleteManyAsync(x => x.Id == pictureId);
            _contentStore.Delete([pictureId]);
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
