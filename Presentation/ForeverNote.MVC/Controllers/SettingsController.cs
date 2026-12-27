using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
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

        public SettingsController(NoteAppSettings noteAppSettings, NotebookWrapper notebookWrapper, ISettingService settingService, ContentStore contentStore, BackupFolders backupFolders)
        {
            _noteAppSettings = noteAppSettings;
            _notebookWrapper = notebookWrapper;
            _settingService = settingService;
            _contentStore = contentStore;
            _backupFolders = backupFolders;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            await SetStorage();
            return View(new SettingsViewModel
            {
                AppName = _noteAppSettings.AppName,
                ShowNotesOfNotebooksInside = _noteAppSettings.ShowNotesOfNotebooksInside,
                MaxImageMegabytes = _noteAppSettings.MaxImageMegabytes,
                ImageHeight = _noteAppSettings.ImageHeight,
            });
        }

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
                MaxImageMegabytes = model.MaxImageMegabytes.Value,
                ImageHeight = model.ImageHeight,
            });

            // It has the number of notes in each notebook
            _notebookWrapper.ClearCache();

            TempData["SettingsSaved"] = true;
            return RedirectToAction(nameof(Index));
        }

        private async Task SetStorage()
        {
            ViewData["Storage"] = await _contentStore.GetStatus();
            ViewData["HasSecondFolder"] = _backupFolders.SecondFolder != null;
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
