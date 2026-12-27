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
        private readonly INoteService _noteService;

        public NoteController(
            INoteService noteService
        )
        {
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
        ////[ProducesResponseType((int)HttpStatusCode.Forbidden)]
        ////[ProducesResponseType((int)HttpStatusCode.OK)]
        ////[ProducesResponseType((int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> CreateNote([FromBody] NoteCreateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            //model = await _mediator.Send(new AddNoteCommand() { Model = model });
            var entity = model.ToEntity();
            //TODO: If the notebook id is null/empty, assign to "Inbox" (aka, the default)
            await _noteService.InsertNoteAsync(entity);
            return Ok(entity);
        }

        // The model has no tags, so keep the ones the note has
        private async Task<Note> GetEntity(NoteUpdateModel model)
        {
            var entity = model.ToEntity();
            var note = await _noteService.GetNoteById(model.Id, isDeleted: true);
            foreach (var tag in note?.NoteTags ?? [])
                entity.NoteTags.Add(tag);
            entity.BodyIsHtml = model.BodyIsHtml ?? note?.BodyIsHtml ?? false;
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

            await _noteService.UpdateNoteAsync(await GetEntity(model));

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

            await _noteService.UpdateNoteAsync(await GetEntity(model), false);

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
            ////var note = await _mediator.Send(new GetGenericQuery<NoteDto, Core.Domain.Notes.Note>(key));
            ////if (!note.Any()) return NotFound();

            ////await _mediator.Send(new DeleteNoteCommand() { Model = note.FirstOrDefault() });
            await _noteService.DeleteNote(note);
            return Ok();
        }
    }
}
