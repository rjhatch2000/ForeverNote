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
        private readonly NoteCardsFactory _noteCardsFactory;

        public TagsController(INoteService noteService, NoteCardsFactory noteCardsFactory)
        {
            _noteService = noteService;
            _noteCardsFactory = noteCardsFactory;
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
            var cards = await _noteCardsFactory.Get(NoteListKind.Tag, tag);
            if (cards.Notes.Count == 0)
                return RedirectToAction(nameof(Index));

            return View(new TagViewModel
            {
                Tag = cards.Notes.SelectMany(x => x.NoteTags).First(x => x.Equals(tag, StringComparison.OrdinalIgnoreCase)),
                Cards = cards,
            });
        }
    }
}
