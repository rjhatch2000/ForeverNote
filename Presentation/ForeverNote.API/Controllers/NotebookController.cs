using ForeverNote.API.Factories.Notebooks;
using ForeverNote.API.Infrastructure.ApiKeys;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notebooks;
using ForeverNote.Services.Notebooks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Swashbuckle.AspNetCore.Annotations;
using System.Net;

namespace ForeverNote.API.Controllers
{

    [Authorize]
    ////[ODataRouteComponent]
    [Route("api/[controller]/[action]")]
    ////[ApiExplorerSettings(IgnoreApi = false, GroupName = "v1")]
    ////[AuthorizeApiAdmin]

    public class NotebookController : ControllerBase
    {
        private readonly INotebookFactory _notebookFactory;
        private readonly INotebookService _notebookService;

        public NotebookController(
            INotebookFactory notebookFactory,
            INotebookService notebookService
        )
        {
            _notebookFactory = notebookFactory;
            _notebookService = notebookService;
        }

        [SwaggerOperation(summary: "Get entity from Notebook by key", OperationId = "GetNotebookById")]
        [HttpGet("{key}")]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetNotebookById(string key)
        {
            //TODO: make sure this is Authorized
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            ////var notebook = await _mediator.Send(new GetGenericQuery<NotebookDto, Core.Domain.Notebooks.Notebook>(key));
            var notebook = await _notebookService.GetNotebookById(key);

            //TODO: Make sure this returns what we expect it to...
            if (string.IsNullOrEmpty(notebook?.Id))
                return NotFound();

            return Ok(notebook.ToUpdateModel());
        }

        [SwaggerOperation(summary: "Get entities from Notebook", OperationId = "GetNotebooks")]
        [HttpGet]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNotebooks()
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            var notebooks = await _notebookService.GetAllNotebooks();
            return Ok(notebooks);
        }

        [SwaggerOperation(summary: "Get entities from Notebook", OperationId = "GetNotebookHierarchy")]
        [HttpGet]
        [AllowAddNotesKey]
        [EnableQuery(HandleNullPropagation = HandleNullPropagationOption.False)]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetNotebookHierarchy()
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            var notebooks = await _notebookService.GetAllNotebooks();
            var notebookList = _notebookFactory.GetNotebookHierarchy(notebooks);
            return Ok(notebookList);
        }

        [SwaggerOperation(summary: "Add new entity to Notebook", OperationId = "CreateNotebook")]
        [HttpPost]
        ////[ProducesResponseType((int)HttpStatusCode.Forbidden)]
        ////[ProducesResponseType((int)HttpStatusCode.OK)]
        ////[ProducesResponseType((int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> CreateNotebook([FromBody] NotebookCreateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            //model = await _mediator.Send(new AddNotebookCommand() { Model = model });
            if (string.IsNullOrWhiteSpace(model?.Name))
                return BadRequest("A notebook needs a name.");

            var entity = model.ToEntity();
            await _notebookService.InsertNotebook(entity);
            return Ok(entity);
        }

        [SwaggerOperation(summary: "Update entity in Notebook", OperationId = "UpdateNotebook")]
        [HttpPut]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> UpdateNotebook([FromBody] NotebookUpdateModel model)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            var notebook = await _notebookService.GetNotebookById(model?.Id);
            if (notebook == null)
                return NotFound();

            // The model doesn't have all of these, and a program may leave out the picture and the order
            var entity = model!.ToEntity();
            entity.IsInbox = notebook.IsInbox;
            entity.PictureId = notebook.PictureId;
            entity.DisplayOrder = model.DisplayOrder ?? notebook.DisplayOrder;
            entity.CreatedOnUtc = notebook.CreatedOnUtc;
            await _notebookService.UpdateNotebook(entity);

            ////var notebook = await _mediator.Send(new GetGenericQuery<NotebookDto, Core.Domain.Notebooks.Notebook>(model.Id));
            ////if (!notebook.Any()) return NotFound();

            ////model = await _mediator.Send(new UpdateNotebookCommand() { Model = model });
            return Ok(model);
        }

        ////[SwaggerOperation(summary: "Update entity in Notebook (delta)", OperationId = "UpdateNotebookPatch")]
        ////[HttpPatch]
        ////[ProducesResponseType((int)HttpStatusCode.Forbidden)]
        ////[ProducesResponseType((int)HttpStatusCode.OK)]
        ////[ProducesResponseType((int)HttpStatusCode.BadRequest)]
        ////[ProducesResponseType((int)HttpStatusCode.NotFound)]
        ////public async Task<IActionResult> Patch([FromODataUri] string key, [FromBody] JsonPatchDocument<NotebookDto> model)
        ////{
        ////    ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

        ////    var notebook = await _mediator.Send(new GetGenericQuery<NotebookDto, Core.Domain.Notebooks.Notebook>(key));
        ////    if (!notebook.Any()) return NotFound();

        ////    var nb = notebook.FirstOrDefault();
        ////    model.ApplyTo(nb);
        ////    await _mediator.Send(new UpdateNotebookCommand() { Model = nb });
        ////    return Ok();
        ////}

        [SwaggerOperation(summary: "Delete entity from Notebook", OperationId = "DeleteNotebook")]
        [HttpDelete]
        [ProducesResponseType((int)HttpStatusCode.Forbidden)]
        [ProducesResponseType((int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> DeleteNotebook(string key)
        {
            ////if (!await _permissionService.Authorize(PermissionSystemName.Notebooks)) return Forbid();

            var notebook = await _notebookService.GetNotebookById(key);
            if (notebook == null)
                return NotFound();
            ////var notebook = await _mediator.Send(new GetGenericQuery<NotebookDto, Core.Domain.Notebooks.Notebook>(key));
            ////if (!notebook.Any()) return NotFound();

            ////await _mediator.Send(new DeleteNotebookCommand() { Model = notebook.FirstOrDefault() });
            await _notebookService.DeleteNotebook(notebook);
            return Ok();
        }
    }
}
