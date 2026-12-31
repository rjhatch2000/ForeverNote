using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Tasks;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("settings")]
    public class SettingsController : Controller
    {
        private readonly NoteAppSettings _noteAppSettings;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly ISettingService _settingService;
        private readonly ContentStore _contentStore;
        private readonly BackupFolders _backupFolders;
        private readonly EmailSender _emailSender;
        private readonly EmailTemplates _emailTemplates;
        private readonly CurrentAccount _currentAccount;
        private readonly AccessLog _accessLog;
        private readonly UsageLimits _usageLimits;

        public SettingsController(NoteAppSettings noteAppSettings, NotebookWrapper notebookWrapper, ISettingService settingService, ContentStore contentStore, BackupFolders backupFolders, EmailSender emailSender, EmailTemplates emailTemplates, CurrentAccount currentAccount, AccessLog accessLog, UsageLimits usageLimits)
        {
            _usageLimits = usageLimits;
            _noteAppSettings = noteAppSettings;
            _notebookWrapper = notebookWrapper;
            _settingService = settingService;
            _contentStore = contentStore;
            _backupFolders = backupFolders;
            _emailSender = emailSender;
            _emailTemplates = emailTemplates;
            _currentAccount = currentAccount;
            _accessLog = accessLog;
        }

        /// <summary>
        /// Most of it is about the whole app, so the others only see what is about themselves
        /// </summary>
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            if (await _currentAccount.Can(Permission.ManageSettings))
                await SetStorage();
            ViewData["Usage"] = await _usageLimits.Get();
            return View(GetModel());
        }

        private SettingsViewModel GetModel() => new()
        {
            AppName = _noteAppSettings.AppName,
            ShowNotesOfNotebooksInside = _noteAppSettings.ShowNotesOfNotebooksInside,
            MaxImageMegabytes = _noteAppSettings.MaxImageMegabytes,
            ImageHeight = _noteAppSettings.ImageHeight,
        };

        [HttpPost("")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> Index(SettingsViewModel model)
        {
            if (!SettingsViewModel.ImageHeights.ContainsKey(model.ImageHeight))
                ModelState.AddModelError(nameof(model.ImageHeight), "Choose one of the sizes.");
            if (!ModelState.IsValid)
            {
                await SetStorage();
                return View(model);
            }

            await _settingService.SaveSetting(new NoteAppSettings
            {
                AppName = model.AppName.Trim(),
                ShowNotesOfNotebooksInside = model.ShowNotesOfNotebooksInside,
                MaxImageMegabytes = model.MaxImageMegabytes!.Value,
                ImageHeight = model.ImageHeight,
            });

            await _accessLog.Add("Changed the settings");

            // It has the number of notes in each notebook
            _notebookWrapper.ClearCacheOfEveryone();

            TempData["SettingsSaved"] = true;
            return RedirectToAction(nameof(Index));
        }

        private async Task SetStorage()
        {
            ViewData["Email"] = _emailSender.Settings;
            ViewData["Storage"] = await _contentStore.GetStatus();
            ViewData["HasSecondFolder"] = _backupFolders.SecondFolder != null;
        }

        /// <summary>
        /// Changes the account that emails are sent with
        /// </summary>
        [HttpPost("email")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> SaveEmail(EmailSettings settings, string password)
        {
            var error = await _emailSender.Save(settings, password);
            if (error != null)
            {
                await SetStorage();
                settings.ProtectedPassword = null;
                ViewData["Email"] = settings;
                ViewData["EmailError"] = "Not saved. " + error;
                ModelState.Clear();
                return View(nameof(Index), GetModel());
            }
            await _accessLog.Add("Changed the email account", details: _emailSender.IsSetUp ? $"{_emailSender.Settings.UserName} at {_emailSender.Settings.Host}" : "Off");
            TempData["EmailMessage"] = "Saved.";
            return RedirectToAction(nameof(Index), null, "email");
        }

        [HttpPost("email/test")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> TestEmail()
        {
            var content = _emailTemplates.Create(QueuedEmailKind.Test, new Dictionary<string, string>());
            var error = content == null ? "The text of this email is missing." : await _emailSender.Send(content);
            TempData[error == null ? "EmailMessage" : "EmailError"] = error ?? "The email was sent. Look if it arrived.";
            return RedirectToAction(nameof(Index), null, "email");
        }

        /// <summary>
        /// Changes where new images, recordings and files go
        /// </summary>
        [HttpPost("storage")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> SaveStorage(bool inDatabase, string folder)
        {
            var error = await _contentStore.Save(inDatabase, folder);
            if (error != null)
            {
                TempData["StorageFolder"] = folder;
                TempData["StorageError"] = "Not saved. " + error;
            }
            else
            {
                await _accessLog.Add("Changed where files are stored", details: inDatabase ? "In the database" : folder);
                TempData["StorageMessage"] = "Saved.";
            }
            return RedirectToAction(nameof(Index), null, "storage");
        }

        /// <summary>
        /// Moves the ones that are somewhere else. It goes on when someone leaves the page.
        /// </summary>
        [HttpPost("storage/move")]
        [RequirePermission(Permission.ManageSettings)]
        public async Task<IActionResult> MoveStorage()
        {
            try
            {
                await _contentStore.Move();
                TempData["StorageMessage"] = "Your files were moved.";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TempData["StorageError"] = "Not everything was moved. Nothing is lost, and you can try again. " + exception.Message;
            }
            return RedirectToAction(nameof(Index), null, "storage");
        }
    }
}
