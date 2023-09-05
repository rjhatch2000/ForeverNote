using ForeverNote.Core.Caching;
using ForeverNote.Core.Caching.Constants;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Note tag service
    /// </summary>
    public partial class NoteTagService : INoteTagService
    {
        ////#region Constants

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// </remarks>
        ////private const string PRODUCTTAG_COUNT_KEY = "ForeverNote.notetag.count";

        /////// <summary>
        /////// Key for all tags
        /////// </summary>
        ////private const string PRODUCTTAG_ALL_KEY = "ForeverNote.notetag.all";

        /////// <summary>
        /////// Key pattern to clear cache
        /////// </summary>
        ////private const string PRODUCTTAG_PATTERN_KEY = "ForeverNote.notetag.";

        /////// <summary>
        /////// Key pattern to clear cache
        /////// </summary>        
        ////private const string PRODUCTS_PATTERN_KEY = "ForeverNote.note.";

        ////#endregion

        #region Fields

        private readonly ICacheBase _cacheBase;
        private readonly IRepository<NoteTag> _noteTagRepository;
        private readonly IRepository<Note> _noteRepository;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        /// <param name="noteTagRepository">Note tag repository</param>
        /// <param name="cacheManager">Cache manager</param>
        /// <param name="mediator">Mediator</param>
        public NoteTagService(
            ICacheBase cacheBase,
            IRepository<NoteTag> noteTagRepository,
            IRepository<Note> noteRepository
            )
        {
            _cacheBase = cacheBase;
            _noteTagRepository = noteTagRepository;
            _noteRepository = noteRepository;
        }

        #endregion

        #region Nested classes

        private class NoteTagWithCount
        {
            public int NoteTagId { get; set; }
            public int NoteCount { get; set; }
        }

        #endregion

        #region Utilities

        /// <summary>
        /// Get note count for each of existing note tag
        /// </summary>
        /// <returns>Dictionary of "note tag ID : note count"</returns>
        private async Task<Dictionary<string, int>> GetNoteCount()
        {
            var key = string.Format(CacheKey.NOTETAG_COUNT_KEY);
            return await _cacheBase.GetAsync(key, async () =>
             {
                 var query = from pt in _noteTagRepository.Table
                             select pt;

                 var dictionary = new Dictionary<string, int>();
                 foreach (var item in query.ToList())
                     dictionary.Add(item.Id, item.Count);
                 return await Task.FromResult(dictionary);
             });
        }

        #endregion

        #region Methods

        /// <summary>
        /// Delete a note tag
        /// </summary>
        /// <param name="noteTag">Note tag</param>
        public virtual async Task DeleteNoteTag(NoteTag noteTag)
        {
            if (noteTag == null)
                throw new ArgumentNullException(nameof(noteTag));

            //update note
            await _noteRepository.Pull(string.Empty, x => x.NoteTags, noteTag.Name);

            //delete tag
            _ = await _noteTagRepository.DeleteAsync(noteTag);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTETAG_PATTERN_KEY);
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityDeleted(noteTag);
        }

        /// <summary>
        /// Gets all note tags
        /// </summary>
        /// <returns>Note tags</returns>
        public virtual async Task<IList<NoteTag>> GetAllNoteTags()
        {
            return await _cacheBase.GetAsync(CacheKey.NOTETAG_ALL_KEY, async () =>
            {
                var query = _noteTagRepository.Table;
                return await Task.FromResult(query.ToList());
            });
        }

        /// <summary>
        /// Gets note tag
        /// </summary>
        /// <param name="noteTagId">Note tag identifier</param>
        /// <returns>Note tag</returns>
        public virtual Task<NoteTag> GetNoteTagById(string noteTagId)
        {
            return _noteTagRepository.GetByIdAsync(noteTagId);
        }

        /// <summary>
        /// Gets note tag by name
        /// </summary>
        /// <param name="name">Note tag name</param>
        /// <returns>Note tag</returns>
        public virtual Task<NoteTag> GetNoteTagByName(string name)
        {
            var query = from pt in _noteTagRepository.Table
                        where pt.Name == name
                        select pt;

            return Task.FromResult(query.FirstOrDefault());
        }

        /// <summary>
        /// Inserts a note tag
        /// </summary>
        /// <param name="noteTag">Note tag</param>
        public virtual async Task InsertNoteTag(NoteTag noteTag)
        {
            if (noteTag == null)
                throw new ArgumentNullException(nameof(noteTag));

            _ = await _noteTagRepository.InsertAsync(noteTag);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTETAG_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityInserted(noteTag);
        }

        /// <summary>
        /// Inserts a note tag
        /// </summary>
        /// <param name="noteTag">Note tag</param>
        public virtual async Task UpdateNoteTag(NoteTag noteTag)
        {
            if (noteTag == null)
                throw new ArgumentNullException(nameof(noteTag));

            var previous = await GetNoteTagById(noteTag.Id);

            _ = await _noteTagRepository.UpdateAsync(noteTag);

            //update on notes
            await _noteRepository.UpdateToSet(x => x.NoteTags, previous.Name, noteTag.Name);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTETAG_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityUpdated(noteTag);
        }

        /// <summary>
        /// Get number of notes
        /// </summary>
        /// <param name="noteTagId">Note tag identifier</param>
        /// <returns>Number of notes</returns>
        public virtual async Task<int> GetNoteCount(string noteTagId)
        {
            var dictionary = await GetNoteCount();
            if (dictionary.ContainsKey(noteTagId))
                return dictionary[noteTagId];

            return 0;
        }

        #endregion
    }
}
