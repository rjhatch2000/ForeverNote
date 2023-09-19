using ForeverNote.Core.Models.Extensions;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Swashbuckle.AspNetCore.Annotations;
using System.Net;

namespace ForeverNote.API.Controllers
{
    //TODO: Add in Jwt Permissions

    ////[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    ////[ODataRouteComponent]
    [Route("api/[controller]/[action]")]
    ////[ApiExplorerSettings(IgnoreApi = false, GroupName = "v1")]
    ////[AuthorizeApiAdmin]
    ////[ServiceFilter(typeof(ModelValidationAttribute))]

    public class TrashController : ControllerBase ////BaseODataController
    {
        private readonly ITrashService _trashService;

        public TrashController(
            ITrashService trashService
        )
        {
            _trashService = trashService;
        }

        [SwaggerOperation(summary: "Get count of Notes in Trash", OperationId = "GetCount")]
        [HttpGet]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetCount()
        {
            //TODO: make sure this is Authorized
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var count = await _trashService.GetNoteCount();

            return Ok(count);
        }

        [SwaggerOperation(summary: "Gets notes from Trash", OperationId = "GetNotes")]
        [HttpGet]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNotes()
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var notes = await _trashService.GetNotes();

            return Ok(notes);
        }

        [SwaggerOperation(summary: "Gets notes from Trash", OperationId = "GetNoteCards")]
        [HttpGet]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNoteCards()
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notes)) return Forbid();

            var notes = await _trashService.GetNotes();

            var noteCards = notes.Select(x => x.ToListModel()).ToList();

            return Ok(noteCards);
        }
    }
}
