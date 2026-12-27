using ForeverNote.API.Infrastructure.ApiKeys;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Models.Notes;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Swashbuckle.AspNetCore.Annotations;
using System.Net;

namespace ForeverNote.API.Controllers
{
    //TODO: Add in Jwt Permissions

    [Authorize]
    ////[ODataRouteComponent]
    [Route("api/[controller]/[action]")]
    ////[ApiExplorerSettings(IgnoreApi = false, GroupName = "v1")]
    ////[AuthorizeApiAdmin]
    ////[ServiceFilter(typeof(ModelValidationAttribute))]

    public class NoteController : ControllerBase ////BaseODataController
    {
        private readonly INoteImageService _noteImageService;
        private readonly INoteService _noteService;

        public NoteController(
            INoteImageService noteImageService,
            INoteService noteService
        )
        {
            _noteImageService = noteImageService;
            _noteService = noteService;
        }

        [SwaggerOperation(summary: "Get entity from Note by key", OperationId = "GetNoteById")]
        [HttpGet("{noteId}")]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetNoteById(string noteId)
        {
            //TODO: make sure this is Authorized
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(key));
            var note = await _noteService.GetNoteById(noteId);

            //TODO: Make sure this returns what we expect it to...
            if (string.IsNullOrEmpty(note?.Id))
                return NotFound();

            return Ok(note.ToModel());
        }

        [SwaggerOperation(summary: "Gets notes from Notebook", OperationId = "GetNotes")]
        [HttpGet]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNotes(
            string notebookId,
            bool isRecursive = true,
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending
        )
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var notes = await _noteService.GetNotesByNotebook(
                notebookId,
                isRecursive,
                orderBy
            );

            return Ok(notes);
        }

        [SwaggerOperation(summary: "Gets notes from Notebook", OperationId = "GetNoteCards")]
        [HttpGet]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNoteCards(
            string notebookId,
            bool isRecursive = true,
            eNoteOrderBy orderNotesBy = eNoteOrderBy.UpdatedDateDescending
        )
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var notes = await _noteService.GetNotesByNotebook(
                notebookId,
                isRecursive,
                orderNotesBy
            );

            var noteCards = notes.Select(x => x.ToListModel()).ToList();

            return Ok(noteCards);
        }

        ////[SwaggerOperation(summary: "Add new entity to Note", OperationId = "CreateNote")]
        [HttpPost]
        [AllowAddNotesKey]
        ////[ProducesResponseType((int)HttpStatusCode.Forbidden)]
        ////[ProducesResponseType((int)HttpStatusCode.OK)]
        ////[ProducesResponseType((int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> CreateNote([FromBody] NoteCreateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            //model = await _mediator.Send(new AddNoteCommand() { Model = model });
            if (string.IsNullOrWhiteSpace(model?.Title) && string.IsNullOrWhiteSpace(model?.Body))
                return BadRequest("A note needs a title or a text.");

            var entity = model.ToEntity();
            // Postgres text can't contain \0
            entity.Title = entity.Title?.Replace("\0", "").Trim();
            await _noteService.SetTags(entity, string.Join(',', model.Tags ?? []));
            // Here and not in an action of its own, so a key that can add notes can't change the ones that exist.
            // The answer doesn't have the ones that aren't images.
            foreach (var image in model.Images?.Where(x => x?.Content != null) ?? [])
                _ = await _noteImageService.AddImageToNewNote(entity, image.Content, image.Title?.Replace("\0", "").Trim(), null);
            // Without a notebook it goes to the Inbox
            await _noteService.InsertNoteAsync(entity);
            return Ok(entity);
        }

        // Null when there is no such note
        private async Task<Note?> GetEntity(NoteUpdateModel? model)
        {
            var note = await _noteService.GetNoteById(model?.Id, isDeleted: true);
            if (note == null)
                return null;

            // The model has no tags, so keep the ones the note has. The day that it was made can't change.
            var entity = model!.ToEntity();
            foreach (var tag in note.NoteTags)
                entity.NoteTags.Add(tag);
            entity.BodyIsHtml = model.BodyIsHtml ?? note.BodyIsHtml;
            entity.CreatedOnUtc = note.CreatedOnUtc;
            return entity;
        }

        [SwaggerOperation(summary: "Update entity in Note", OperationId = "UpdateNote")]
        [HttpPut]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> UpdateNote([FromBody] NoteUpdateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var entity = await GetEntity(model);
            if (entity == null)
                return NotFound();
            await _noteService.UpdateNoteAsync(entity);

            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(model.Id));
            ////if (!note.Any()) return NotFound();

            ////model = await _mediator.Send(new UpdateNoteCommand() { Model = model });
            return Ok(model);
        }

        [SwaggerOperation(summary: "Update a Notes Pinned Status", OperationId = "UpdateNotePinStatus")]
        [HttpPut]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> UpdateNotePinStatus([FromBody] NoteUpdateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var entity = await GetEntity(model);
            if (entity == null)
                return NotFound();
            await _noteService.UpdateNoteAsync(entity, false);

            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(model.Id));
            ////if (!note.Any()) return NotFound();

            ////model = await _mediator.Send(new UpdateNoteCommand() { Model = model });
            return Ok(model);
        }

        ////[SwaggerOperation(summary: "Update entity in Note (delta)", OperationId = "UpdateNotePatch")]
        ////[HttpPatch]
        ////[ProducesResponseType((int)HttpStatusCode.Forbidden)]
        ////[ProducesResponseType((int)HttpStatusCode.OK)]
        ////[ProducesResponseType((int)HttpStatusCode.BadRequest)]
        ////[ProducesResponseType((int)HttpStatusCode.NotFound)]
        ////public async Task<IActionResult> Patch([FromODataUri] string key, [FromBody] JsonPatchDocument<NoteDto> model)
        ////{
        ////    ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

        ////    var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(key));
        ////    if (!note.Any()) return NotFound();

        ////    var nb = note.FirstOrDefault();
        ////    model.ApplyTo(nb);
        ////    await _mediator.Send(new UpdateNoteCommand() { Model = nb });
        ////    return Ok();
        ////}

        [SwaggerOperation(summary: "Soft Delete entity from Note", OperationId = "SoftDeleteNote")]
        [HttpDelete]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> SoftDeleteNote(string key)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var note = await _noteService.GetNoteById(key);
            if (note == null)
                return NotFound();
            note.IsDeleted = true;
            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(key));
            ////if (!note.Any()) return NotFound();

            ////await _mediator.Send(new DeleteNoteCommand() { Model = note.FirstOrDefault() });
            await _noteService.UpdateNoteAsync(note, false);
            return Ok();
        }

        [SwaggerOperation(summary: "Delete entity from Note", OperationId = "DeleteNote")]
        [HttpDelete]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> DeleteNote(string key)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var note = await _noteService.GetNoteById(key);
            if (note == null)
                return NotFound();
            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(key));
            ////if (!note.Any()) return NotFound();

            ////await _mediator.Send(new DeleteNoteCommand() { Model = note.FirstOrDefault() });
            await _noteService.DeleteNote(note);
            return Ok();
        }
    }
}
