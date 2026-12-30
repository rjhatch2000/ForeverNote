using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The unchecked items of all checklists
    /// </summary>
    public class NoteTaskList
    {
        private readonly INoteService _noteService;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly NoteSortSetting _noteSortSetting;
        private readonly ProjectService _projectService;

        public NoteTaskList(INoteService noteService, NotebookWrapper notebookWrapper, NoteSortSetting noteSortSetting, ProjectService projectService)
        {
            _noteService = noteService;
            _notebookWrapper = notebookWrapper;
            _noteSortSetting = noteSortSetting;
            _projectService = projectService;
        }

        /// <param name="filter">Which unchecked items, or null for all</param>
        public async Task<IList<NoteTasksViewModel>> Get(Func<NoteTask, bool>? filter = null)
        {
            var notes = await _noteService.GetNotesWithChecklist(await _noteSortSetting.Get());
            var notebookNames = (await _notebookWrapper.GetNotebooks()).ToDictionary(x => x.Id, x => x.Name);

            // Those are in the list of tasks already
            var links = await _projectService.GetNoteLinks();

            return notes
                .Select(x => new NoteTasksViewModel
                {
                    Note = x,
                    NotebookName = notebookNames.GetValueOrDefault(x.NotebookId ?? ""),
                    Tasks = NoteBody.GetTasks(x.Body).Where(task => !task.IsDone && !links.Contains((x.Id, task.TaskId)) && (filter == null || filter(task))).ToList(),
                })
                .Where(x => x.Tasks.Count > 0)
                .ToList();
        }
    }
}
