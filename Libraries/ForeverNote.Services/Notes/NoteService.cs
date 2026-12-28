using ForeverNote.Core;
using ForeverNote.Core.Caching;
using ForeverNote.Core.Caching.Constants;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain;
using ForeverNote.Core.Domain.Catalog;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Tasks;
using Microsoft.EntityFrameworkCore;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Notebooks;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Note service
    /// </summary>
    public partial class NoteService : INoteService
    {
        ////#region Constants
        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : note ID
        /////// </remarks>
        ////private const string NOTES_BY_ID_KEY = "ForeverNote.note.id-{0}";
        /////// <summary>
        /////// Key pattern to clear cache
        /////// </summary>
        ////private const string NOTES_PATTERN_KEY = "ForeverNote.note.";

        /////// <summary>
        /////// Key pattern to clear cache
        /////// </summary>
        ////private const string NOTES_SHOWONHOMEPAGE = "ForeverNote.note.showonhomepage";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : user ID
        /////// </remarks>
        ////private const string NOTES_CUSTOMER_ROLE = "ForeverNote.note.cr-{0}";
        ////private const string NOTES_CUSTOMER_ROLE_PATTERN = "ForeverNote.note.cr";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : user ID
        /////// </remarks>
        ////private const string NOTES_CUSTOMER_TAG = "ForeverNote.note.ct-{0}";
        ////private const string NOTES_CUSTOMER_TAG_PATTERN = "ForeverNote.note.ct";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : user ID
        /////// </remarks>
        ////private const string NOTES_CUSTOMER_PERSONAL = "ForeverNote.note.personal-{0}";
        ////private const string NOTES_CUSTOMER_PERSONAL_PATTERN = "ForeverNote.note.personal";

        ////#endregion

        #region Fields

        private readonly IRepository<Note> _noteRepository;
        private readonly INotebookService _notebookService;
        private readonly IRepository<Picture> _pictureRepository;
        private readonly IRepository<NoteRecording> _recordingRepository;
        private readonly IRepository<NoteFile> _fileRepository;
        private readonly ContentStore _contentStore;
        private readonly IRepository<NoteAlert> _alertRepository;

        ////private readonly IRepository<NoteTag> _noteTagRepository;
        ////private readonly IRepository<User> _userRepository;
        ////private readonly IRepository<UserTagNote> _userTagNoteRepository;
        private readonly ICacheBase _cacheBase;
        ////private readonly IWorkContext _workContext;
        ////private readonly CatalogSettings _catalogSettings;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        public NoteService(
            ICacheBase cacheBase,
            ////ICacheManager cacheManager,
            IRepository<Note> noteRepository,
            INotebookService notebookService,
            IRepository<Picture> pictureRepository,
            IRepository<NoteRecording> recordingRepository,
            IRepository<NoteFile> fileRepository,
            ContentStore contentStore,
            IRepository<NoteAlert> alertRepository
            ////IRepository<User> userRepository,
            ////IRepository<UserTagNote> userTagNoteRepository,
            ////IRepository<NoteTag> noteTagRepository,
            ////IWorkContext workContext,
            ////CatalogSettings catalogSettings
        )
        {
            _cacheBase = cacheBase;
            ////_cacheManager = cacheManager;
            _noteRepository = noteRepository;
            _notebookService = notebookService;
            _pictureRepository = pictureRepository;
            _recordingRepository = recordingRepository;
            _fileRepository = fileRepository;
            _contentStore = contentStore;
            _alertRepository = alertRepository;
            ////_userRepository = userRepository;
            ////_userTagNoteRepository = userTagNoteRepository;
            ////_noteTagRepository = noteTagRepository;
            ////_workContext = workContext;
            ////_catalogSettings = catalogSettings;
            ///
            
            // TODO : This is here to help clean up some data; can delete when ready for release
            RunOnce().Wait();
        }

        #endregion

        // TODO : This is here to help clean up some data; can delete when ready for release
        private async Task RunOnce()
        {
            ////var notes = _noteRepository.Table.ToList();

            ////foreach ( Note note in notes )
            ////{
            ////    note.IsDeleted = false;
            ////    await UpdateNote(note, false);
            ////}
        }

        #region Methods

        #region Notes

        /// <summary>
        /// Delete a note
        /// </summary>
        /// <param name="note">Note</param>
        public virtual async Task DeleteNote(Note note)
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            //////delete note tags
            ////var existingNoteTags = _noteTagRepository.Table.Where(x => note.NoteTags.ToList().Contains(x.Name)).ToList();
            ////foreach (var tag in existingNoteTags)
            ////{
            ////    tag.NoteId = note.Id;
            ////    await DeleteNoteTag(tag);
            ////}

            //not from the note that was passed in, it may miss images that were added later
            var pictureIds = (await _noteRepository.GetByIdAsync(note.Id))?.NotePictures.Select(x => x.PictureId).ToList();

            //deleted note
            _ = await _noteRepository.DeleteAsync(note);

            //and its images, recordings, files and alerts
            if (pictureIds?.Count > 0)
                await _pictureRepository.DeleteManyAsync(x => pictureIds.Contains(x.Id));
            var contentIds = pictureIds ?? new();
            contentIds.AddRange(await _recordingRepository.Table.Where(x => x.NoteId == note.Id).Select(x => x.Id).ToListAsync());
            contentIds.AddRange(await _fileRepository.Table.Where(x => x.NoteId == note.Id).Select(x => x.Id).ToListAsync());
            await _recordingRepository.DeleteManyAsync(x => x.NoteId == note.Id);
            await _fileRepository.DeleteManyAsync(x => x.NoteId == note.Id);
            _contentStore.Delete(contentIds);
            await _alertRepository.DeleteManyAsync(x => x.NoteId == note.Id);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

        }

        /// <summary>
        /// Gets all notes displayed on the home page
        /// </summary>
        /// <returns>Notes</returns>
        public virtual async Task<IList<string>> GetAllNotesDisplayedOnHomePage()
        {
            var query = _noteRepository.Table
                .Where(x => x.ShowOnHomePage)
                .OrderBy(x => x.DisplayOrder)
                .ThenBy(x => x.Title)
                .Select(x => x.Id);

            return await Task.FromResult(query.ToList());
        }

        /// <summary>
        /// Gets note
        /// </summary>
        /// <param name="noteId">Note identifier</param>
        /// <param name="fromDB">get data from db (not from cache)</param>
        /// <returns>Note</returns>
        public virtual async Task<Note> GetNoteById(string noteId, bool isDeleted = false, bool fromDB = false)
        {
            if (string.IsNullOrEmpty(noteId))
                return null;

            if (fromDB)
                return await _noteRepository.GetByIdAsync(noteId);

            var key = string.Format(CacheKey.NOTES_BY_ID_KEY, noteId);
            var note = await _cacheBase.GetAsync(key, () => _noteRepository.GetByIdAsync(noteId));

            // TODO: Can probs be refactored...

            // If the note isn't flagged as deleted, return it
            if (note == null)
                return null;
            else if (!note.IsDeleted)
                return note;
            // If the note is deleted, but we want deleted records, return the note
            else if (note.IsDeleted && isDeleted)
                return note;
            // The note either wasn't found, or the note was flagged for deletion, and we didn't ask for a deleted record.
            else
                return null;
        }

        /// <summary>
        /// Gets note for order
        /// </summary>
        /// <param name="noteId">Note identifier</param>
        /// <returns>Note</returns>
        public virtual async Task<Note> GetNoteByIdIncludeArch(string noteId)
        {
            if (string.IsNullOrEmpty(noteId))
                return null;
            var note = await _noteRepository.GetByIdAsync(noteId);
            return note;
        }

        /// <summary>
        /// Get notes by identifiers
        /// </summary>
        /// <param name="noteIds">Note identifiers</param>
        /// <returns>Notes</returns>
        public virtual async Task<IList<Note>> GetNotesByIds(string[] noteIds)
        {
            if (noteIds == null || noteIds.Length == 0)
                return new List<Note>();

            var notes = new List<Note>();
            foreach (var id in noteIds)
            {
                var note = await GetNoteById(id);
                if (note != null)
                    notes.Add(note);
            }
            return notes;
        }

        /// <summary>
        /// Get notes by Notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <returns>Notes</returns>
        public virtual async Task<IList<Note>> GetNotesByNotebook(
            string notebookId,
            bool isRecursive = true,
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending,
            bool showDeleted = false
        )
        {
            var notebooks = !isRecursive ? [] : (await _notebookService.GetAllNotebooksByParentNotebookId(notebookId, includeAllLevels: true))
                .Select(x => x.Id)
                .ToList();
            //notebooks.Add(await _notebookService.GetNotebookById(notebookId));
            notebooks.Add(notebookId);

            /*
            var query = from p in _noteRepository.Table
                        join n in notebooks on p.NotebookId equals n.Id
                        select p;
            */

            var query = _noteRepository.Table
                .Where(n => notebooks.Any(x => x == n.NotebookId))
                .Where(n => n.IsDeleted == showDeleted);
            ////var query = _noteRepository.Table.Where(n => n.NotebookId == notebookId);

            ////_noteRepository.Table.

            return await Task.FromResult(query.Sort(orderBy).ToList());
        }

        /// <summary>
        /// Get notes by Notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <returns>Notes</returns>
        public virtual async Task<IList<Note>> GetPinnedNotes(
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending
        )
        {
            var query = _noteRepository.Table
                .Where(n => n.ShowOnHomePage && !n.IsDeleted);

            return await Task.FromResult(query.Sort(orderBy).ToList());
        }

        /// <summary>
        /// Get notes by Notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <returns>Notes</returns>
        public virtual async Task<int> GetPinnedNoteCountAsync()
        {
            var query = _noteRepository.Table
                .Where(n => n.ShowOnHomePage && !n.IsDeleted);

            return await Task.FromResult(query.Count());
        }

        // NoteBody writes it like this
        private IQueryable<Note> NotesWithChecklist => _noteRepository.Table
            .Where(x => !x.IsDeleted && x.BodyIsHtml && x.Body.Contains("<ul class=\"checklist\""));

        public virtual async Task<IList<Note>> GetNotesWithChecklist(eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending)
        {
            return await Task.FromResult(NotesWithChecklist.Sort(orderBy).ToList());
        }

        public virtual async Task<int> GetOpenTaskCountAsync()
        {
            var bodies = NotesWithChecklist.Select(x => x.Body).ToList();
            return await Task.FromResult(bodies.Sum(x => NoteBody.GetTasks(x).Count(task => !task.IsDone)));
        }

        public virtual async Task<IList<Note>> GetAllNotes(eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending)
        {
            return await Task.FromResult(_noteRepository.Table.Where(n => !n.IsDeleted).Sort(orderBy).ToList());
        }

        public virtual async Task<int> GetNoteCountAsync()
        {
            return await Task.FromResult(_noteRepository.Table.Count(n => !n.IsDeleted));
        }

        public virtual async Task<IList<Note>> GetRecentNotes(int count = 20)
        {
            return await Task.FromResult(_noteRepository.Table
                .Where(n => !n.IsDeleted)
                .OrderByDescending(n => n.LastViewedOn > n.UpdatedOnUtc ? n.LastViewedOn : n.UpdatedOnUtc)
                .Take(count)
                .ToList());
        }

        public virtual async Task<IList<Note>> SearchNotes(IList<string> terms)
        {
            if (terms == null || terms.Count == 0)
                return new List<Note>();

            var query = _noteRepository.Table.Where(n => !n.IsDeleted);
            foreach (var term in terms)
            {
                var lowerTerm = term.ToLowerInvariant();
                query = query.Where(n => n.Title.ToLower().Contains(lowerTerm)
                    || (n.BodyText ?? n.Body).ToLower().Contains(lowerTerm)
                    || n.NoteTags.Any(t => t.ToLower().Contains(lowerTerm))
                    || _recordingRepository.Table.Any(r => r.NoteId == n.Id && r.Title.ToLower().Contains(lowerTerm))
                    || _fileRepository.Table.Any(f => f.NoteId == n.Id && f.Name.ToLower().Contains(lowerTerm)));
            }

            return await Task.FromResult(query
                .ToList()
                .OrderByDescending(n => terms.All(t => n.Title?.Contains(t, StringComparison.OrdinalIgnoreCase) == true))
                .ThenByDescending(n => n.UpdatedOnUtc)
                .ToList());
        }

        public virtual async Task<IList<NoteTag>> GetTagsInUse(string ignoreNoteId = null)
        {
            // The tags on the notes are all there is; the table of NoteTag isn't used
            var tags = _noteRepository.Table
                .Where(n => !n.IsDeleted && n.Id != ignoreNoteId)
                .Select(n => n.NoteTags)
                .ToList();

            return await Task.FromResult(tags
                .SelectMany(x => x ?? new List<string>())
                .GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Select(x => new NoteTag { Name = x.Key, Count = x.Count() })
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList());
        }

        public virtual async Task<IList<Note>> GetNotesByTag(string tag, eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending)
        {
            // Postgres text can't contain \0
            var lowerTag = (tag ?? "").Replace("\0", "").ToLowerInvariant();
            return await Task.FromResult(_noteRepository.Table
                .Where(n => !n.IsDeleted && n.NoteTags.Any(t => t.ToLower() == lowerTag))
                .Sort(orderBy)
                .ToList());
        }

        public virtual async Task SetTags(Note note, string tags)
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var names = (tags ?? "").Replace('\0', ' ')
                .Split(',')
                // "#work" is the same as "work"
                .Select(x => string.Join(' ', x.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).TrimStart('#').Trim())
                .Where(x => x != "")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var tagsInUse = names.Count > 0 ? await GetTagsInUse(ignoreNoteId: note.Id) : new List<NoteTag>();

            note.NoteTags.Clear();
            foreach (var name in names)
                note.NoteTags.Add(tagsInUse.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Name ?? name);
        }

        public virtual async Task UpdateLastViewedAsync(Note note)
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            note.LastViewedOn = DateTime.UtcNow;
            await _noteRepository.UpdateField(note.Id, x => x.LastViewedOn, note.LastViewedOn);
        }

        public virtual async Task SetPinnedAsync(Note note, bool isPinned)
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            note.ShowOnHomePage = isPinned;
            await _noteRepository.UpdateField(note.Id, x => x.ShowOnHomePage, isPinned);

            await _cacheBase.RemoveAsync(string.Format(CacheKey.NOTES_BY_ID_KEY, note.Id));
        }

        /// <summary>
        /// Inserts a note
        /// </summary>
        /// <param name="note">Note</param>
        public virtual async Task InsertNoteAsync(Note note)
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            if (string.IsNullOrEmpty(note.NotebookId) || await _notebookService.GetNotebookById(note.NotebookId) == null)
                note.NotebookId = (await _notebookService.GetOrCreateInbox()).Id;

            NoteBody.Prepare(note);

            //insert
            _ = await _noteRepository.InsertAsync(note);

            //clear cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityInserted(note);
        }

        /// <summary>
        /// Updates the note
        /// </summary>
        /// <param name="note">Note</param>
        public virtual async Task UpdateNoteAsync(
            Note note,
            bool updateUpdatedOnField = true
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            NoteBody.Prepare(note);

            //update
            var update = UpdateBuilder<Note>.Create()
                .Set(x => x.IsDeleted, note.IsDeleted)
                .Set(x => x.AdminComment, note.AdminComment)
                .Set(x => x.AllowBackInStockSubscriptions, note.AllowBackInStockSubscriptions)
                .Set(x => x.CreatedOnUtc, note.CreatedOnUtc)
                .Set(x => x.UserRoles, note.UserRoles)
                .Set(x => x.DeliveryDateId, note.DeliveryDateId)
                .Set(x => x.DisplayOrder, note.DisplayOrder)
                .Set(x => x.DisplayOrderNotebook, note.DisplayOrderNotebook)
                .Set(x => x.Flag, note.Flag)
                .Set(x => x.Body, note.Body)
                .Set(x => x.BodyIsHtml, note.BodyIsHtml)
                .Set(x => x.BodyText, note.BodyText)
                .Set(x => x.IncBothDate, note.IncBothDate)
                .Set(x => x.IsRecurring, note.IsRecurring)
                .Set(x => x.Locales, note.Locales)
                .Set(x => x.MarkAsNew, note.MarkAsNew)
                .Set(x => x.MarkAsNewStartDateTimeUtc, note.MarkAsNewStartDateTimeUtc)
                .Set(x => x.MarkAsNewEndDateTimeUtc, note.MarkAsNewEndDateTimeUtc)
                .Set(x => x.NotebookId, note.NotebookId)
                .Set(x => x.NoteTags, note.NoteTags)
                .Set(x => x.Title, note.Title)
                .Set(x => x.OnSale, note.OnSale)
                .Set(x => x.RecurringCycleLength, note.RecurringCycleLength)
                .Set(x => x.RecurringCyclePeriodId, note.RecurringCyclePeriodId)
                .Set(x => x.RecurringTotalCycles, note.RecurringTotalCycles)
                ////.Set(x => x.ShortBody, note.ShortBody)
                .Set(x => x.ShowOnHomePage, note.ShowOnHomePage)
                .Set(x => x.SubjectToAcl, note.SubjectToAcl)
                .Set(x => x.UnitId, note.UnitId)
                .Set(x => x.GenericAttributes, note.GenericAttributes)
                //.Set(x => x.UpdatedOnUtc, DateTime.UtcNow)
                
                ;

            if (updateUpdatedOnField)
                _ = update.Set(x => x.UpdatedOnUtc, DateTime.UtcNow);

            await _noteRepository.UpdateOneAsync(x => x.Id == note.Id, update);

            //cache
            await _cacheBase.RemoveAsync(string.Format(CacheKey.NOTES_BY_ID_KEY, note.Id));
            ////await _cacheManager.RemoveByPrefix(CacheKey.NOTES_CUSTOMER_PERSONAL_PATTERN);
            ////await _cacheManager.RemoveByPrefix(CacheKey.NOTES_CUSTOMER_ROLE_PATTERN);
            ////await _cacheManager.RemoveByPrefix(CacheKey.NOTES_CUSTOMER_TAG_PATTERN);

            //////event notification
            ////await _mediator.EntityUpdated(note);
        }

        ////public virtual async Task UpdateMostView(string noteId, int qty)
        ////{
        ////    var update = new UpdateDefinitionBuilder<Note>().Inc(x => x.Viewed, qty);
        ////    await _noteRepository.Collection.UpdateManyAsync(x => x.Id == noteId, update);
        ////}

        //TODO: Add a parameter to see if we want to get a recursive count, or nah
        /// <summary>
        /// Get (visible) note number in certain notebook
        /// </summary>
        /// <param name="user">User</param>
        /// <param name="notebookIds">Notebook identifiers</param>
        /// <returns>Note number</returns>
        public virtual int GetNotebookNoteCount(string notebookId = null, bool isRecursive = true)
        {
            //////validate "categoryIds" parameter
            ////if (notebookIds != null && notebookIds.Contains(""))
            ////    _ = notebookIds.Remove("");

            var notebooks = !isRecursive ? [] : _notebookService.GetAllNotebooksByParentNotebookId(notebookId, includeAllLevels: true)
                .Result
                .Select(x => x.Id)
                .ToList();
            //notebooks.Add(await _notebookService.GetNotebookById(notebookId));
            notebooks.Add(notebookId);

            var query = _noteRepository.Table
                .Where(n => notebooks.Any(x => x == n.NotebookId))
                .Where(n => !n.IsDeleted);

            ////category filtering
            ////if (notebookIds != null && notebookIds.Any())
            ////{
            ////    query = query.Where(p => p.NoteNotebooks.Any(x => notebookIds.Contains(x.NotebookId)));
            ////}

            ////if (!ignoreAcl)
            ////{
            ////    //ACL (access control list)
            ////    var allowedCustomerGroupsIds = customer.GetCustomerGroupIds();
            ////    query = from p in query
            ////            where !p.LimitedToGroups || allowedCustomerGroupsIds.Any(x => p.CustomerGroups.Contains(x))
            ////            select p;
            ////}

            ////if (!string.IsNullOrEmpty(storeId) && !ignoreStore)
            ////{
            ////    //Limited to stores rules
            ////    query = from p in query
            ////            where !p.LimitedToStores || p.Stores.Contains(storeId)
            ////            select p;
            ////}

            return Convert.ToInt32(query.Count());
        }

        /// <summary>
        /// Search notes
        /// </summary>
        /// <param name="filterableSpecificationAttributeOptionIds">The specification attribute option identifiers applied to loaded notes (all pages)</param>
        /// <param name="loadFilterableSpecificationAttributeOptionIds">A value indicating whether we should load the specification attribute option identifiers applied to loaded notes (all pages)</param>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>
        /// <param name="notebookIds">Notebook identifiers</param>
        /// <param name="manufacturerId">Manufacturer identifier; "" to load all records</param>
        /// <param name="vendorId">Vendor identifier; "" to load all records</param>
        /// <param name="warehouseId">Warehouse identifier; "" to load all records</param>
        /// <param name="visibleIndividuallyOnly">A values indicating whether to load only notes marked as "visible individually"; "false" to load all records; "true" to load "visible individually" only</param>
        /// <param name="featuredNotes">A value indicating whether loaded notes are marked as featured (relates only to notebooks and manufacturers). 0 to load featured notes only, 1 to load not featured notes only, null to load all notes</param>
        /// <param name="priceMin">Minimum price; null to load all records</param>
        /// <param name="priceMax">Maximum price; null to load all records</param>
        /// <param name="noteTag">Note tag name; "" to load all records</param>
        /// <param name="keywords">Keywords</param>
        /// <param name="searchDescriptions">A value indicating whether to search by a specified "keyword" in note descriptions</param>
        /// <param name="searchSku">A value indicating whether to search by a specified "keyword" in note SKU</param>
        /// <param name="searchNoteTags">A value indicating whether to search by a specified "keyword" in note tags</param>
        /// <param name="languageId">Language identifier (search for text searching)</param>
        /// <param name="filteredSpecs">Filtered note specification identifiers</param>
        /// <param name="orderBy">Order by</param>
        /// <param name="showHidden">A value indicating whether to show hidden records</param>
        /// <param name="overridePublished">
        /// null - process "Published" property according to "showHidden" parameter
        /// true - load only "Published" notes
        /// false - load only "Unpublished" notes
        /// </param>
        /// <returns>Notes</returns>
        public virtual async Task<(IPagedList<Note> notes, IList<string> filterableSpecificationAttributeOptionIds)> SearchNotesAsync(
            int pageIndex = 0,
            int pageSize = int.MaxValue,
            IList<string> notebookIds = null,
            bool markedAsNewOnly = false,
            bool? featuredNotes = null,
            string noteTag = "",
            string keywords = null,
            bool searchDescriptions = false,
            bool searchNoteTags = false,
            string languageId = "",
            NoteSortingEnum orderBy = NoteSortingEnum.Position
        )
        {
            throw new NotImplementedException();
            ////var model = await _mediator.Send(new GetSearchNotesQuery()
            ////{
            ////    User = _workContext.CurrentUser,
            ////    PageIndex = pageIndex,
            ////    PageSize = pageSize,
            ////    NotebookIds = notebookIds,
            ////    MarkedAsNewOnly = markedAsNewOnly,
            ////    FeaturedNotes = featuredNotes,
            ////    NoteTag = noteTag,
            ////    Keywords = keywords,
            ////    SearchDescriptions = searchDescriptions,
            ////    SearchNoteTags = searchNoteTags,
            ////    LanguageId = languageId,
            ////    OrderBy = orderBy,
            ////};

            ////return model;
        }

        /// <summary>
        /// Update Interval properties
        /// </summary>
        /// <param name="Interval">Interval</param>
        /// <param name="IntervalUnit">Interval unit</param>
        /// <param name="includeBothDates">Include both dates</param>
        public virtual async Task UpdateIntervalPropertiesAsync(string noteId, int interval, IntervalUnit intervalUnit, bool includeBothDates)
        {
            var note = await GetNoteById(noteId)
                ?? throw new NotFoundException("Note");

            ////var filter = Builders<Note>.Filter.Eq("Id", note.Id);
            var update = UpdateBuilder<Note>.Create()
                    .Set(x => x.Interval, interval)
                    .Set(x => x.IntervalUnitId, (int)intervalUnit)
                    .Set(x => x.IncBothDate, includeBothDates);

            await _noteRepository.UpdateOneAsync(x => x.Id == noteId, update);

            //////event notification
            ////await _mediator.EntityUpdated(note);

            //cache
            await _cacheBase.RemoveAsync(string.Format(CacheKey.NOTES_BY_ID_KEY, note.Id));

        }

        #endregion

        #region Note pictures       
        /// <summary>
        /// Inserts a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        public virtual async Task InsertNotePicture(NotePicture notePicture, string noteId)
        {
            if (notePicture == null)
                throw new ArgumentNullException(nameof(notePicture));

            await _noteRepository.AddToSet(noteId, x => x.NotePictures, notePicture);

            //cache
            await _cacheBase.RemoveByPrefix(string.Format(CacheKey.NOTES_BY_ID_KEY, noteId));

            //////event notification
            ////await _mediator.EntityInserted(notePicture);
        }

        /// <summary>
        /// Updates a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        public virtual async Task UpdateNotePicture(NotePicture notePicture, string noteId)
        {
            if (notePicture == null)
                throw new ArgumentNullException(nameof(notePicture));

            await _noteRepository.UpdateToSet(noteId, x => x.NotePictures, z => z.Id, notePicture.Id, notePicture);

            //cache
            await _cacheBase.RemoveByPrefix(string.Format(CacheKey.NOTES_BY_ID_KEY, noteId));

            //////event notification
            ////await _mediator.EntityUpdated(notePicture);
        }
        /// <summary>
        /// Deletes a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        public virtual async Task DeleteNotePicture(NotePicture notePicture, string noteId)
        {
            if (notePicture == null)
                throw new ArgumentNullException(nameof(notePicture));

            await _noteRepository.PullFilter(noteId, x => x.NotePictures, x => x.Id, notePicture.Id);

            //cache
            await _cacheBase.RemoveByPrefix(string.Format(CacheKey.NOTES_BY_ID_KEY, noteId));

            //////event notification
            ////await _mediator.EntityDeleted(notePicture);
        }
        #endregion

        #region Suggested notes

        /////// <summary>
        /////// Gets suggested notes for user tags
        /////// </summary>
        /////// <param name="userTagIds">User role ids</param>
        /////// <returns>Notes</returns>
        ////public virtual async Task<IList<Note>> GetSuggestedNotes(string[] userTagIds)
        ////{
        ////    return await _cacheManager.GetAsync(string.Format(CacheKey.NOTES_CUSTOMER_TAG, string.Join(",", userTagIds)), async () =>
        ////    {
        ////        var query = from cr in _userTagNoteRepository.Table
        ////                    where userTagIds.Contains(cr.UserTagId)
        ////                    orderby cr.DisplayOrder
        ////                    select cr.NoteId;

        ////        var noteIds = query.ToList();

        ////        var notes = new List<Note>();
        ////        var ids = await GetNotesByIds(noteIds.Distinct().ToArray());
        ////        foreach (var note in ids)
        ////            notes.Add(note);

        ////        return notes;
        ////    });
        ////}

        #endregion

        #endregion
    }
}
