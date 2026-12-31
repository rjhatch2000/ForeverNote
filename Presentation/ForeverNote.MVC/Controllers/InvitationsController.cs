using ForeverNote.API.Infrastructure.Owners;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Invite others to make an account. For who has a role that allows it.
    /// </summary>
    [Authorize]
    [Route("settings/invitations")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class InvitationsController : Controller
    {
        private readonly AccountRegistration _registration;
        private readonly CurrentAccount _currentAccount;
        private readonly IUserService _userService;

        public InvitationsController(AccountRegistration registration, CurrentAccount currentAccount, IUserService userService)
        {
            _registration = registration;
            _currentAccount = currentAccount;
            _userService = userService;
        }

        private async Task<User?> GetSender() => await _currentAccount.Get() is { } user && _registration.CanInvite(user) ? user : null;

        private IActionResult Deny() => AccessDenied.GetResult(HttpContext, "You can't invite others. Ask an administrator.");

        private async Task<IActionResult> Show(User user, string? email = null)
        {
            var invitations = _registration.GetInvitations(user);
            var senders = new Dictionary<string, string>();
            foreach (var id in invitations.Select(x => x.InvitedByUserId).Distinct().Where(x => x != user.Id))
                senders[id] = (await _userService.GetUserById(id))?.Email ?? "";
            return View(nameof(Index), new InvitationsViewModel(invitations, senders, email));
        }

        [HttpGet("")]
        public async Task<IActionResult> Index() => await GetSender() is { } user ? await Show(user) : Deny();

        [HttpPost("")]
        public async Task<IActionResult> Create(string? email)
        {
            if (await GetSender() is not { } user)
                return Deny();

            var (link, isQueued, error) = await _registration.Invite(user, email ?? "", $"{Request.Scheme}://{Request.Host}");
            if (link == null)
            {
                ModelState.AddModelError("email", error);
                return await Show(user, email);
            }

            // The link is only shown once: TempData forgets it after this
            TempData["InvitationLink"] = link;
            TempData["InvitationMessage"] = isQueued ? $"The invitation is on its way to {email!.Trim()}. You can also send this link yourself."
                : error == null ? $"Send this link to {email!.Trim()}."
                : $"The email couldn't be sent, so send this link to {email!.Trim()} yourself.{(await _currentAccount.Can(Permission.ManageSettings) ? " " + error : "")}";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("cancel")]
        public async Task<IActionResult> Cancel(string id)
        {
            if (await GetSender() is not { } user)
                return Deny();
            await _registration.Cancel(user, id);
            return RedirectToAction(nameof(Index));
        }
    }
}
