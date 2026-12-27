using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("tags")]
    public class TagsController : Controller
    {
        private readonly INoteService _noteService;
        private readonly NoteSortSetting _noteSortSetting;

        public TagsController(INoteService noteService, NoteSortSetting noteSortSetting)
        {
            _noteService = noteService;
            _noteSortSetting = noteSortSetting;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return View(await _noteService.GetTagsInUse());
        }

        // The tag is in the query, because it can contain any character
        [HttpGet("notes")]
        public async Task<IActionResult> Notes(string tag)
        {
            var notes = await _noteService.GetNotesByTag(tag, await _noteSortSetting.Get());
            if (notes.Count == 0)
                return RedirectToAction(nameof(Index));

            return View(new TagViewModel
            {
                Tag = notes.SelectMany(x => x.NoteTags).First(x => x.Equals(tag, StringComparison.OrdinalIgnoreCase)),
                Notes = notes,
            });
        }
    }
}
