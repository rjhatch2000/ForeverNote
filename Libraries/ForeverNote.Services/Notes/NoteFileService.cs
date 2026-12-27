using ForeverNote.Core.Caching;
using ForeverNote.Core.Caching.Constants;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Tasks;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    public class NoteFileService : INoteFileService
    {
        /// <summary>A form can't be much larger than this</summary>
        public const int MAX_MEGABYTES = 100;
        private const int MAX_NAME_LENGTH = 200;

        private readonly ICacheBase _cacheBase;
        private readonly IRepository<Note> _noteRepository;
        private readonly IRepository<NoteFile> _fileRepository;
        private readonly ContentStore _contentStore;

        public NoteFileService(ICacheBase cacheBase, IRepository<Note> noteRepository, IRepository<NoteFile> fileRepository, ContentStore contentStore)
        {
            _cacheBase = cacheBase;
            _noteRepository = noteRepository;
            _fileRepository = fileRepository;
            _contentStore = contentStore;
        }

        public async Task<IList<NoteFile>> GetFiles(string noteId)
        {
            return await GetInfo(_fileRepository.Table.Where(x => x.NoteId == noteId));
        }

        public async Task<NoteFile> GetFile(string noteId, string fileId)
        {
            return (await GetInfo(_fileRepository.Table.Where(x => x.Id == fileId && x.NoteId == noteId))).FirstOrDefault();
        }

        public Task<Stream> Open(NoteFile file)
        {
            return _contentStore.Open(file.Id, () => _fileRepository.Table.Where(x => x.Id == file.Id).Select(x => x.Content).FirstOrDefaultAsync());
        }

        public async Task<IList<NoteFile>> Search(IEnumerable<string> noteIds, IEnumerable<string> terms)
        {
            var ids = noteIds.ToList();
            var lowerTerms = terms.Select(x => x.ToLowerInvariant()).ToList();
            return await GetInfo(_fileRepository.Table.Where(x => ids.Contains(x.NoteId) && lowerTerms.Any(term => x.Name.ToLower().Contains(term))));
        }

        private static async Task<IList<NoteFile>> GetInfo(IQueryable<NoteFile> files)
        {
            return await files
                .OrderBy(x => x.CreatedOnUtc).ThenBy(x => x.Id)
                .Select(x => new NoteFile { Id = x.Id, NoteId = x.NoteId, Name = x.Name, Size = x.Size, CreatedOnUtc = x.CreatedOnUtc })
                .ToListAsync();
        }

        public async Task AddFile(Note note, byte[] content, string name)
        {
            await AddFileToNewNote(note, content, name, DateTime.UtcNow);
            await SetUpdated(note);
        }

        public async Task AddFileToNewNote(Note note, byte[] content, string name, DateTime createdOnUtc)
        {
            var file = new NoteFile
            {
                NoteId = note.Id,
                Name = CleanName(name),
                Size = content.Length,
                CreatedOnUtc = createdOnUtc,
            };
            file.Content = await _contentStore.Add(file.Id, content);
            _ = await _fileRepository.InsertAsync(file);
        }

        public async Task RemoveFile(Note note, string fileId)
        {
            if (await GetFile(note.Id, fileId) == null)
                return;

            await _fileRepository.DeleteManyAsync(x => x.Id == fileId);
            _contentStore.Delete([fileId]);
            await SetUpdated(note);
        }

        private async Task SetUpdated(Note note)
        {
            await _noteRepository.UpdateField(note.Id, x => x.UpdatedOnUtc, DateTime.UtcNow);
            await _cacheBase.RemoveByPrefix(string.Format(CacheKey.NOTES_BY_ID_KEY, note.Id));
        }

        private static string CleanName(string name)
        {
            // Some browsers send the whole path. Postgres text can't contain \0.
            name = (name ?? "").Split('/', '\\').Last();
            name = string.Concat(name.Where(x => !char.IsControl(x))).Trim();
            if (name == "")
                return "File";
            if (name.Length <= MAX_NAME_LENGTH)
                return name;

            // The extension says what it is
            var extension = Path.GetExtension(name);
            return extension.Length > 20 ? name[..MAX_NAME_LENGTH] : name[..(MAX_NAME_LENGTH - extension.Length)] + extension;
        }
    }
}
