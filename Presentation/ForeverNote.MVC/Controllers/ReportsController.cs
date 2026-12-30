using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Reports;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// How much there is in the app and how that grows. Only numbers, never what is in it.
    /// </summary>
    [Authorize]
    [RequirePermission(Permission.ViewReports)]
    [Route("reports")]
    public class ReportsController : Controller
    {
        private const int MAX_PAGE = 100_000;

        private readonly UsageReport _usageReport;
        private readonly CurrentAccount _currentAccount;
        private readonly IUserService _userService;

        public ReportsController(UsageReport usageReport, CurrentAccount currentAccount, IUserService userService)
        {
            _usageReport = usageReport;
            _currentAccount = currentAccount;
            _userService = userService;
        }

        private static int GetPeriod(int days) => ReportViewModel.Periods.Any(x => x.Days == days) ? days : 30;

        // Of 30 days, the first one is the start: what there was before the first change
        private static DateOnly? GetStart(int period) => period == 0 ? null : DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-period);

        /// <param name="days">0 for everything</param>
        [HttpGet("")]
        public async Task<IActionResult> Index(int days = 30, UsageOrder order = UsageOrder.Email, int page = 1)
        {
            var period = GetPeriod(days);
            var from = GetStart(period);
            page = Math.Clamp(page, 1, MAX_PAGE);
            var seesAccounts = await _currentAccount.Can(Permission.ViewAccountUsage);
            var (accounts, hasMore) = seesAccounts ? await _usageReport.GetAccounts(from, order, page) : (null, false);
            return View(new ReportViewModel
            {
                Period = period,
                Days = await _usageReport.GetTotals(from, seesAccounts ? 1 : UsageReport.MIN_ACCOUNTS),
                CountedOnUtc = await _usageReport.GetLastTime(),
                HidesSmallTotals = !seesAccounts,
                Accounts = accounts,
                Order = order,
                Page = page,
                HasMore = hasMore,
            });
        }

        [HttpGet("accounts/{id}")]
        [RequirePermission(Permission.ViewAccountUsage)]
        public async Task<IActionResult> Account(string id, int days = 30)
        {
            if (await _userService.GetUserById(id) is not { Deleted: false } user)
                return NotFound();
            var period = GetPeriod(days);
            return View(nameof(Index), new ReportViewModel
            {
                Period = period,
                Days = await _usageReport.GetDays(id, GetStart(period)),
                CountedOnUtc = await _usageReport.GetLastTime(),
                AccountId = id,
                AccountEmail = user.Email,
            });
        }
    }
}
