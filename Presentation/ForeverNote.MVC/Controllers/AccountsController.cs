using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The people who can sign in. Each has notes, notebooks, projects and so on that the others can't see.
    /// </summary>
    [Authorize]
    [RequirePermission(Permission.ViewAccounts)]
    [Route("settings/accounts")]
    public class AccountsController : Controller
    {
        private readonly IRepository<User> _userRepository;
        private readonly IUserService _userService;
        private readonly AccountRegistration _registration;
        private readonly PasswordResetLinks _passwordResetLinks;
        private readonly RoleService _roleService;
        private readonly CurrentAccount _currentAccount;
        private readonly AccessLog _accessLog;
        private readonly AccountDeletion _accountDeletion;
        private readonly InactiveAccounts _inactiveAccounts;

        public AccountsController(IRepository<User> userRepository, IUserService userService, AccountRegistration registration,
            PasswordResetLinks passwordResetLinks, RoleService roleService, CurrentAccount currentAccount, AccessLog accessLog, AccountDeletion accountDeletion,
            InactiveAccounts inactiveAccounts)
        {
            _userRepository = userRepository;
            _userService = userService;
            _registration = registration;
            _passwordResetLinks = passwordResetLinks;
            _roleService = roleService;
            _currentAccount = currentAccount;
            _accessLog = accessLog;
            _accountDeletion = accountDeletion;
            _inactiveAccounts = inactiveAccounts;
        }

        private IList<User> GetUsers()
        {
            return _userRepository.Table.Where(x => !x.Deleted && !x.IsSystemAccount && (x.Active || x.ApprovalAskedOnUtc == null)).OrderByDescending(x => x.RoleIds.Contains(Role.ADMINISTRATOR_ID)).ThenBy(x => x.Email).ToList();
        }

        [HttpGet("")]
        public async Task<IActionResult> Index() => await Show(new AccountsViewModel());

        private async Task<ViewResult> Show(AccountsViewModel model, RegistrationSettings? registration = null, InactivitySettings? inactivity = null)
        {
            model.Users = GetUsers();
            model.Waiting = _registration.GetWaiting();
            model.Registration = registration ?? _registration.Settings;
            model.Inactivity = inactivity ?? _inactiveAccounts.Settings;
            model.CanEmailLinks = _passwordResetLinks.IsAvailable;
            model.Roles = _roleService.GetRoles().Where(x => !x.IsEveryone).ToList();
            var user = await _currentAccount.Get();
            model.CanManage = model.Users.Where(x => _roleService.CanManage(user, x)).Select(x => x.Id).ToHashSet();
            model.CanGive = model.Roles.Where(x => _roleService.CanGive(user, x)).Select(x => x.Id).ToHashSet();
            return View(nameof(Index), model);
        }

        /// <summary>
        /// Changes who can register. Also the address in the links for a new password, so it isn't for everyone who manages accounts.
        /// </summary>
        [HttpPost("registration")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> SaveRegistration(RegistrationSettings settings)
        {
            // It says what is wrong itself
            ModelState.Clear();
            if (await _registration.Save(settings) is { } error)
            {
                ViewData["RegistrationError"] = error;
                return await Show(new AccountsViewModel(), settings);
            }
            await _accessLog.Add("Changed who can register", details: $"{settings.Mode}, {settings.Address}");
            TempData["AccountMessage"] = "Saved.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Changes when accounts that nobody uses are deleted
        /// </summary>
        [HttpPost("inactivity")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> SaveInactivity(InactivitySettings settings)
        {
            // A text that isn't a number would become the default
            var error = ModelState.IsValid ? await _inactiveAccounts.Save(settings) : "Enter whole numbers of months.";
            ModelState.Clear();
            if (error != null)
            {
                ViewData["InactivityError"] = error;
                return await Show(new AccountsViewModel(), inactivity: settings);
            }
            await _accessLog.Add("Changed when inactive accounts are deleted",
                details: settings.IsEnabled ? $"Inactive after {settings.InactiveMonths} months, deleted after {settings.DeleteMonths}" : "Never");
            TempData["AccountMessage"] = "Saved.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("approve")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> Approve(string id)
        {
            if (await _registration.Approve(id) is not { } user)
                return NotFound();
            await _accessLog.Add("Approved the account", user);
            TempData["AccountMessage"] = $"{user.Email} can sign in now.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("decline")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> Decline(string id)
        {
            if (await _registration.Decline(id) is not { } user)
                return NotFound();
            await _accessLog.Add("Declined the account", user);
            TempData["AccountMessage"] = $"{user.Email} was declined.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Gives one user other roles. Works at once, also for who is signed in.
        /// </summary>
        [HttpPost("roles")]
        [RequirePermission(Permission.ManageRoles)]
        public async Task<IActionResult> SetRoles(string id, string[] roleIds)
        {
            if (await GetOther(id) is not { } user || await _roleService.SetRoles((await _currentAccount.Get()).Id, id, roleIds) is not { } names)
                return NotFound();
            var text = names.Count == 0 ? "no extra roles" : string.Join(", ", names);
            await _accessLog.Add("Changed the roles of", user, $"Now: {text}");
            TempData["AccountMessage"] = $"{user.Email} has {text} now.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Switched off, all logins and keys of the user stop working at once. Nothing is deleted.
        /// </summary>
        [HttpPost("active")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> SetActive(string id, bool isActive)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();

            user.Active = isActive;
            await _userService.UpdateActive(user);
            await _accessLog.Add(isActive ? "Switched on the account" : "Switched off the account", user);
            TempData["AccountMessage"] = isActive ? $"{user.Email} can sign in again." : $"{user.Email} can't sign in anymore. The notes are still there.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Deletes an account that is switched off, with everything in it. Only for administrators: it can't be undone.
        /// </summary>
        [HttpPost("delete")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> Delete(string id)
        {
            if ((await _currentAccount.Get()) is not { IsAdministrator: true } || await GetOther(id) is not { } user)
                return NotFound();

            if (await _accountDeletion.DeleteOther(user) is { } error)
                TempData["AccountError"] = $"{user.Email} wasn't deleted. {error}";
            else
                TempData["AccountMessage"] = $"{user.Email} was deleted, with everything in the account.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// For someone who forgot the password. Choosing one for them would let the chooser sign in and read their notes.
        /// </summary>
        [HttpPost("resetlink")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> SendResetLink(string id)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();

            if (await _passwordResetLinks.Send(user) is { } error)
            {
                TempData["AccountError"] = $"{user.Email} didn't get a link. {error}";
                return RedirectToAction(nameof(Index));
            }
            await _accessLog.Add("Emailed a link for a new password to", user);
            TempData["AccountMessage"] = $"A link for a new password is on its way to {user.Email}. It works for {PasswordResetLinks.MINUTES} minutes.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// After too many wrong passwords
        /// </summary>
        [HttpPost("unlock")]
        [RequirePermission(Permission.ManageAccounts)]
        public async Task<IActionResult> Unlock(string id)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();

            user.FailedLoginAttempts = 0;
            user.CannotLoginUntilDateUtc = null;
            await _userService.UpdateUserLastLoginDate(user);
            await _accessLog.Add("Unlocked the account", user);
            TempData["AccountMessage"] = $"{user.Email} can try to sign in again.";
            return RedirectToAction(nameof(Index));
        }

        // Not the own account: nobody could come back after switching that off. And not of someone who can do more.
        private async Task<User?> GetOther(string id)
        {
            return await _userService.GetUserById(id) is { Deleted: false, IsSystemAccount: false } user && (user.Active || user.ApprovalAskedOnUtc == null)
                && _roleService.CanManage(await _currentAccount.Get(), user) ? user : null;
        }
    }
}
