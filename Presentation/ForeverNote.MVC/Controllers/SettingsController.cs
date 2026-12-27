using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Configuration;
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

        public SettingsController(NoteAppSettings noteAppSettings, NotebookWrapper notebookWrapper, ISettingService settingService)
        {
            _noteAppSettings = noteAppSettings;
            _notebookWrapper = notebookWrapper;
            _settingService = settingService;
        }

        [HttpGet("")]
        public IActionResult Index()
        {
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
                return View(model);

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
    }
}
