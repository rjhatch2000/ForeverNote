using ForeverNote.Blazor.Models;
using ForeverNote.Blazor.Services;
using ForeverNote.Core.Domain.Notes;

namespace ForeverNote.Blazor.Factories
{
    public class NotebookFactory
    {
        ////public static IList<NotebookModel> PrepareNotebooks()
        ////{
        ////    var notebooks = NotebookData.GetNotebooks();

        ////    var model = new List<NotebookModel>();

        ////    // recursive anonymous function
        ////    IList<NotebookModel> prepareChildNotebooks(string id)
        ////    {
        ////        var childNotebooks = notebooks.Where(x => x.ParentNotebookId == id).ToList();

        ////        if (!childNotebooks.Any())
        ////            return new List<NotebookModel>();

        ////        return childNotebooks
        ////            .Select(x =>
        ////                new  NotebookModel {
        ////                    Notebook = x,
        ////                    ChildNotebooks = prepareChildNotebooks(x.Id),
        ////                    //ChildNotebooks = new List<NotebookModel>(),
        ////                }).ToList();
        ////    }

        ////    foreach (var notebook in notebooks.Where(x=> string.IsNullOrEmpty(x.ParentNotebookId)))
        ////    {
        ////        model.Add(
        ////            new NotebookModel
        ////            {
        ////                Notebook = notebook,
        ////                ChildNotebooks = prepareChildNotebooks(notebook.Id),
        ////            }
        ////        );
        ////    }

        ////    return model;
        ////}

        public static IList<Note> PrepareNotes()
        {
            ////return NoteService.GetNotes();
            return new List<Note>();
        }
    }
}
