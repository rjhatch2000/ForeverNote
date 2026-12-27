using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private const int MAX_NOTES = 8;

        private readonly INoteService _noteService;
        private readonly IScheduleTaskService _scheduleTaskService;
        private readonly ScheduleTaskRunner _scheduleTaskRunner;

        public HomeController(
            INoteService noteService,
            IScheduleTaskService scheduleTaskService,
            ScheduleTaskRunner scheduleTaskRunner
        )
        {
            _noteService = noteService;
            _scheduleTaskService = scheduleTaskService;
            _scheduleTaskRunner = scheduleTaskRunner;
        }

        public async Task<IActionResult> Index()
        {
            var pinnedNotes = await _noteService.GetPinnedNotes();
            var shownPinnedNotes = pinnedNotes.Take(MAX_NOTES).ToList();
            var recentNotes = await _noteService.GetRecentNotes(MAX_NOTES + shownPinnedNotes.Count);

            return View(new HomeViewModel
            {
                PinnedNotes = shownPinnedNotes,
                HasMorePinnedNotes = pinnedNotes.Count > MAX_NOTES,
                // Don't show a note twice
                RecentNotes = recentNotes.ExceptBy(shownPinnedNotes.Select(x => x.Id), x => x.Id).Take(MAX_NOTES).ToList(),
                FailingTasks = (await _scheduleTaskService.GetAllTasks()).Where(_scheduleTaskRunner.IsFailing).ToList(),
            });
        }

        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        public IActionResult Test()
        {
            return Content("Works.");
        }
    }
}
