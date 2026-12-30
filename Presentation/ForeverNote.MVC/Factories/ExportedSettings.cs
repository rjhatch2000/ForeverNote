using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using ForeverNote.Services.Users;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The settings in an export. Not the folders and the email account: those belong to this computer, or are private.
    /// </summary>
    public class ExportedSettings
    {
        private readonly NoteAppSettings _noteAppSettings;
        private readonly ISettingService _settingService;
        private readonly INoteService _noteService;
        private readonly NoteSortSetting _noteSortSetting;
        private readonly ScratchpadSetting _scratchpadSetting;
        private readonly ReviewSetting _reviewSetting;
        private readonly RewardSetting _rewardSetting;
        private readonly CurrentAccount _currentAccount;

        public ExportedSettings(
            NoteAppSettings noteAppSettings, ISettingService settingService, INoteService noteService, NoteSortSetting noteSortSetting,
            ScratchpadSetting scratchpadSetting, ReviewSetting reviewSetting, RewardSetting rewardSetting, CurrentAccount currentAccount)
        {
            _noteAppSettings = noteAppSettings;
            _settingService = settingService;
            _noteService = noteService;
            _noteSortSetting = noteSortSetting;
            _scratchpadSetting = scratchpadSetting;
            _reviewSetting = reviewSetting;
            _rewardSetting = rewardSetting;
            _currentAccount = currentAccount;
        }

        public async Task<NoteExportData.SettingsData> Get()
        {
            // What was earned, and not since when: tasks in the trash count too, and those aren't in the export
            var rewards = await _rewardSetting.GetStatus();
            return new NoteExportData.SettingsData
            {
                AppName = _noteAppSettings.AppName,
                ShowNotesOfNotebooksInside = _noteAppSettings.ShowNotesOfNotebooksInside,
                MaxImageMegabytes = _noteAppSettings.MaxImageMegabytes,
                ImageHeight = _noteAppSettings.ImageHeight,
                NoteOrder = (await _noteSortSetting.Get()).ToString(),
                ScratchpadNoteId = (await _scratchpadSetting.Get())?.Id,
                LastReviewOnUtc = await _reviewSetting.GetLast(),
                Rewards = rewards == null ? null : new() { Every = rewards.Every, Progress = rewards.Progress, Available = rewards.Available },
            };
        }

        /// <summary>
        /// Uses the ones of an import. What isn't possible stays as it is.
        /// </summary>
        /// <param name="exportedOnUtc">What was done since then counts for the rewards</param>
        public async Task Set(NoteExportData.SettingsData settings, DateTime exportedOnUtc)
        {
            var name = settings.AppName?.Replace("\0", "").Trim();
            // These are for everyone
            if (await _currentAccount.Can(Permission.ManageSettings))
            {
                await _settingService.SaveSetting(new NoteAppSettings
                {
                    AppName = name?.Length is > 0 and <= 40 ? name : _noteAppSettings.AppName,
                    ShowNotesOfNotebooksInside = settings.ShowNotesOfNotebooksInside,
                    MaxImageMegabytes = settings.MaxImageMegabytes is > 0 and <= SettingsViewModel.MAX_IMAGE_MEGABYTES ? settings.MaxImageMegabytes : _noteAppSettings.MaxImageMegabytes,
                    ImageHeight = SettingsViewModel.ImageHeights.ContainsKey(settings.ImageHeight) ? settings.ImageHeight : _noteAppSettings.ImageHeight,
                });
            }

            if (Enum.TryParse<eNoteOrderBy>(settings.NoteOrder, out var order))
                await _noteSortSetting.Set(order);
            // Not one that is in the trash here
            if (settings.ScratchpadNoteId != null && await _noteService.GetNoteById(settings.ScratchpadNoteId, fromDB: true) is { IsDeleted: false } note)
                await _scratchpadSetting.Set(note.Id);
            if (settings.LastReviewOnUtc is { } review && !(await _reviewSetting.GetLast() >= review))
                await _reviewSetting.SetLast(review);

            var now = DateTime.UtcNow;
            await _rewardSetting.Set(settings.Rewards is { Every: > 0 and <= RewardPlan.MAX_EVERY } rewards
                ? new RewardPlan(rewards.Every, exportedOnUtc < now ? exportedOnUtc : now, Math.Clamp(rewards.Progress, 0, rewards.Every - 1), rewards.Available)
                : null);
        }
    }
}
