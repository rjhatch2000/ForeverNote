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
    public class NoteRecordingService : INoteRecordingService
    {
        /// <summary>About three and a half hours. A form can't be much larger than this.</summary>
        public const int MAX_MEGABYTES = 100;
        public const int MAX_TITLE_LENGTH = 500;

        private readonly ICacheBase _cacheBase;
        private readonly IRepository<Note> _noteRepository;
        private readonly IRepository<NoteRecording> _recordingRepository;
        private readonly ContentStore _contentStore;

        public NoteRecordingService(
            ICacheBase cacheBase,
            IRepository<Note> noteRepository,
            IRepository<NoteRecording> recordingRepository,
            ContentStore contentStore
        )
        {
            _cacheBase = cacheBase;
            _noteRepository = noteRepository;
            _recordingRepository = recordingRepository;
            _contentStore = contentStore;
        }

        public async Task<IList<NoteRecording>> GetRecordings(string noteId)
        {
            return await GetInfo(_recordingRepository.Table.Where(x => x.NoteId == noteId));
        }

        public async Task<IList<NoteRecording>> Search(IEnumerable<string> noteIds, IEnumerable<string> terms)
        {
            var ids = noteIds.ToList();
            var lowerTerms = terms.Select(x => x.ToLowerInvariant()).ToList();
            return await GetInfo(_recordingRepository.Table.Where(x => ids.Contains(x.NoteId) && lowerTerms.Any(term => x.Title.ToLower().Contains(term))));
        }

        private static async Task<IList<NoteRecording>> GetInfo(IQueryable<NoteRecording> recordings)
        {
            return await recordings
                .OrderBy(x => x.CreatedOnUtc).ThenBy(x => x.Id)
                .Select(x => new NoteRecording
                {
                    Id = x.Id,
                    NoteId = x.NoteId,
                    Title = x.Title,
                    MimeType = x.MimeType,
                    DurationSeconds = x.DurationSeconds,
                    CreatedOnUtc = x.CreatedOnUtc,
                })
                .ToListAsync();
        }

        public async Task<NoteRecording> GetRecording(string noteId, string recordingId)
        {
            return (await GetInfo(_recordingRepository.Table.Where(x => x.Id == recordingId && x.NoteId == noteId))).FirstOrDefault();
        }

        public Task<Stream> Open(NoteRecording recording)
        {
            return _contentStore.Open(recording.Id, () => _recordingRepository.Table.Where(x => x.Id == recording.Id).Select(x => x.Content).FirstOrDefaultAsync());
        }

        public async Task<bool> AddRecording(Note note, byte[] content, string title, int durationSeconds)
        {
            if (!await AddRecordingToNewNote(note, content, title, durationSeconds, DateTime.UtcNow))
                return false;

            await SetUpdated(note);
            return true;
        }

        public async Task<bool> AddRecordingToNewNote(Note note, byte[] content, string title, int durationSeconds, DateTime createdOnUtc)
        {
            var mimeType = GetMimeType(content);
            if (mimeType == null)
                return false;

            var recording = new NoteRecording
            {
                NoteId = note.Id,
                Title = CleanTitle(title),
                MimeType = mimeType,
                DurationSeconds = Math.Max(durationSeconds, 0),
                Size = content.Length,
                CreatedOnUtc = createdOnUtc,
            };
            recording.Content = await _contentStore.Add(recording.Id, content);
            _ = await _recordingRepository.InsertAsync(recording);
            return true;
        }

        public async Task<bool> RenameRecording(Note note, string recordingId, string title)
        {
            if (!await _recordingRepository.Table.AnyAsync(x => x.Id == recordingId && x.NoteId == note.Id))
                return false;

            await _recordingRepository.UpdateField(recordingId, x => x.Title, CleanTitle(title));
            await SetUpdated(note);
            return true;
        }

        public async Task RemoveRecording(Note note, string recordingId)
        {
            if (await GetRecording(note.Id, recordingId) == null)
                return;

            await _recordingRepository.DeleteManyAsync(x => x.Id == recordingId);
            _contentStore.Delete([recordingId]);
            await SetUpdated(note);
        }

        private async Task SetUpdated(Note note)
        {
            await _noteRepository.UpdateField(note.Id, x => x.UpdatedOnUtc, DateTime.UtcNow);
            await _cacheBase.RemoveByPrefix(string.Format(CacheKey.NOTES_BY_ID_KEY, note.Id));
        }

        private static string CleanTitle(string title)
        {
            // Postgres text can't contain \0
            title = title?.Replace("\0", "").Trim();
            if (string.IsNullOrEmpty(title))
                return "Recording";
            return title.Length > MAX_TITLE_LENGTH ? title[..MAX_TITLE_LENGTH] : title;
        }

        /// <summary>
        /// Looks at the content, because the name and type that the browser sends can be anything
        /// </summary>
        private static string GetMimeType(ReadOnlySpan<byte> content)
        {
            // Edge, Chrome and Firefox
            if (content.StartsWith(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }))
                return "audio/webm";
            // Safari
            if (content.Length > 12 && content[4..].StartsWith("ftyp"u8))
                return "audio/mp4";
            // Older versions of Firefox
            if (content.StartsWith("OggS"u8))
                return "audio/ogg";
            return null;
        }
    }
}
