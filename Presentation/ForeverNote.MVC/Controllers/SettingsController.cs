using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Tasks;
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

        public SettingsController(NoteAppSettings noteAppSettings, NotebookWrapper notebookWrapper, ISettingService settingService, ContentStore contentStore, BackupFolders backupFolders, EmailSender emailSender)
        {
            _noteAppSettings = noteAppSettings;
            _notebookWrapper = notebookWrapper;
            _settingService = settingService;
            _contentStore = contentStore;
            _backupFolders = backupFolders;
            _emailSender = emailSender;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            await SetStorage();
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

            // It has the number of notes in each notebook
            _notebookWrapper.ClearCache();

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
            TempData["EmailMessage"] = "Saved.";
            return RedirectToAction(nameof(Index), null, "email");
        }

        [HttpPost("email/test")]
        public async Task<IActionResult> TestEmail()
        {
            var error = await _emailSender.Send("Test of " + _noteAppSettings.AppName, "Your alerts can be emailed to you.\n");
            TempData[error == null ? "EmailMessage" : "EmailError"] = error ?? "The email was sent. Look if it arrived.";
            return RedirectToAction(nameof(Index), null, "email");
        }

        /// <summary>
        /// Changes where new images, recordings and files go
        /// </summary>
        [HttpPost("storage")]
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
                TempData["StorageMessage"] = "Saved.";
            }
            return RedirectToAction(nameof(Index), null, "storage");
        }

        /// <summary>
        /// Moves the ones that are somewhere else. It goes on when someone leaves the page.
        /// </summary>
        [HttpPost("storage/move")]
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
