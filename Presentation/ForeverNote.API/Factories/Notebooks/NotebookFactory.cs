using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notebooks;
using ForeverNote.Services.Notes;

namespace ForeverNote.API.Factories.Notebooks
{
    public class NotebookFactory : INotebookFactory
    {

        private readonly INoteService _noteService;
        private readonly NoteAppSettings _noteAppSettings;

        public NotebookFactory(
            INoteService noteService,
            NoteAppSettings noteAppSettings
        )
        {
            _noteService = noteService;
            _noteAppSettings = noteAppSettings;
        }

        public IList<NotebookListModel> GetNotebookHierarchy(IList<Notebook> notebooks)
        {
            var model = new List<NotebookListModel>();

            // recursive anonymous function
            IList<NotebookListModel> prepareChildNotebooks(string id)
            {
                var childNotebooks = notebooks.Where(x => x.ParentNotebookId == id).ToList();

                if (!childNotebooks.Any())
                    return new List<NotebookListModel>();

                return childNotebooks
                    .Select(x =>
                        x.ToListModel(
                            children: prepareChildNotebooks(x.Id),
                            noteCount: _noteService.GetNotebookNoteCount(x.Id, _noteAppSettings.ShowNotesOfNotebooksInside)
                        )
                    ).ToList();
            }

            foreach (var notebook in notebooks.Where(x => string.IsNullOrEmpty(x.ParentNotebookId)))
            {
                model.Add(
                    notebook.ToListModel(
                        children: prepareChildNotebooks(notebook.Id),
                        noteCount: _noteService.GetNotebookNoteCount(notebook.Id, _noteAppSettings.ShowNotesOfNotebooksInside)
                    )
                );
            }

            return model;
        }
    }
}
