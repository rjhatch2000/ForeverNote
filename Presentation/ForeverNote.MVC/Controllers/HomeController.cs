using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using ForeverNote.Services.Tasks;
using ForeverNote.Services.Users;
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
        private readonly NoteTaskList _noteTaskList;
        private readonly ScratchpadSetting _scratchpadSetting;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly ITrashService _trashService;
        private readonly ProjectService _projectService;
        private readonly HatService _hatService;
        private readonly ReviewSetting _reviewSetting;
        private readonly RewardSetting _rewardSetting;
        private readonly CurrentAccount _currentAccount;
        private readonly AccountRegistration _registration;

        public HomeController(
            INoteService noteService,
            IScheduleTaskService scheduleTaskService,
            ScheduleTaskRunner scheduleTaskRunner,
            NoteTaskList noteTaskList,
            ScratchpadSetting scratchpadSetting,
            NotebookWrapper notebookWrapper,
            ITrashService trashService,
            ProjectService projectService,
            HatService hatService,
            ReviewSetting reviewSetting,
            RewardSetting rewardSetting,
            CurrentAccount currentAccount,
            AccountRegistration registration
        )
        {
            _noteService = noteService;
            _scheduleTaskService = scheduleTaskService;
            _scheduleTaskRunner = scheduleTaskRunner;
            _noteTaskList = noteTaskList;
            _scratchpadSetting = scratchpadSetting;
            _notebookWrapper = notebookWrapper;
            _trashService = trashService;
            _projectService = projectService;
            _hatService = hatService;
            _reviewSetting = reviewSetting;
            _rewardSetting = rewardSetting;
            _currentAccount = currentAccount;
            _registration = registration;
        }

        public async Task<IActionResult> Index()
        {
            // Don't show a note twice
            var scratchpad = await _scratchpadSetting.Get();
            var pinnedNotes = (await _noteService.GetPinnedNotes()).Where(x => x.Id != scratchpad?.Id).ToList();
            var shownPinnedNotes = pinnedNotes.Take(MAX_NOTES).ToList();
            var recentNotes = await _noteService.GetRecentNotes(MAX_NOTES + shownPinnedNotes.Count + 1);

            // It can be tomorrow already where the browser is. tasks.js leaves out what isn't due there.
            var lastDay = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

            var projects = (await _projectService.GetProjects()).ToDictionary(x => x.Id);

            var tasksForNow = await _hatService.GetTasks(BrowserDay.GetToday(Request));

            TaskRowViewModel GetRow(ProjectTask task) => new(task, projects.GetValueOrDefault(task.ProjectId ?? ""));

            return View(new HomeViewModel
            {
                Scratchpad = scratchpad,
                DueTasks = new TasksViewModel(
                    await _noteTaskList.Get(x => x.DueOn <= lastDay),
                    (await _projectService.GetOpenTasks(lastDay)).Where(x => !x.IsWaitingOn).Select(GetRow).ToList(),
                    []),
                DailyTasks = new DailyTasksViewModel((await _projectService.GetDailyTasks()).Select(GetRow).ToList(), BrowserDay.GetToday(Request), []),
                HasTasksForTime = tasksForNow.Any(x => x.Effort != TaskEffort.None),
                RewardCount = Math.Max(0, (await _rewardSetting.GetStatus())?.Available ?? 0),
                IsReviewDue = TaskReview.IsDue(await _reviewSetting.GetLast(), tasksForNow, BrowserDay.GetTimeZone(Request)),
                WaitingTasks = (await _projectService.GetWaitingTasks()).Select(GetRow).ToList(),
                PinnedNotes = shownPinnedNotes,
                HasMorePinnedNotes = pinnedNotes.Count > MAX_NOTES,
                RecentNotes = recentNotes.ExceptBy(shownPinnedNotes.Select(x => x.Id).Append(scratchpad?.Id), x => x.Id).Take(MAX_NOTES).ToList(),
                IsNew = recentNotes.Count == 0 && await _trashService.GetNoteCount() == 0,
                FailingTasks = await _currentAccount.Can(Permission.ManageScheduledTasks) ? (await _scheduleTaskService.GetAllTasks()).Where(_scheduleTaskRunner.IsFailing).ToList() : [],
                WaitingAccountCount = await _currentAccount.Can(Permission.ManageAccounts) ? _registration.GetWaiting().Count : 0,
            });
        }

        [HttpPost]
        public async Task<IActionResult> CreateScratchpad()
        {
            await _scratchpadSetting.Create();
            _notebookWrapper.ClearCache();

            // note-editor.js puts the cursor in it
            return Redirect("/#scratchpad");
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
