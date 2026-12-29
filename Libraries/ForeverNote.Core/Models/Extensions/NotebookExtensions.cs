using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Models.Notebooks;
using System.Collections.Generic;

namespace ForeverNote.Core.Models.Extensions
{
    public static class NotebookExtensions
    {
        public static Notebook ToEntity(this NotebookCreateModel model)
        {
            return new Notebook()
            {
                //Id = model.Id,
                Name = model.Name,
                Description = model.Description,
                ParentNotebookId = model.ParentNotebookId,
            };
        }

        public static Notebook ToEntity(this NotebookUpdateModel model)
        {
            return new Notebook()
            {
                Id = model.Id,
                Name = model.Name,
                Description = model.Description,
                ParentNotebookId = model.ParentNotebookId,
                PictureId = model.PictureId,
                PageSize = model.PageSize,
                Pinned = model.Pinned,
                NavigationExpanded = model.NavigationExpanded,
                ////FeaturedNotesOnHomePage = model.FeaturedNotesOnHomePage,
                ////ShowOnSearchBox = model.ShowOnSearchBox,
                ////SearchBoxDisplayOrder = model.SearchBoxDisplayOrder,
                DisplayOrder = model.DisplayOrder ?? Notebook.DEFAULT_DISPLAY_ORDER,
                ////Flag = model.Flag,
                ////FlagStyle = model.FlagStyle,
                Icon = model.Icon,
                DefaultSort = model.DefaultSort,
                ////HideOnCatalog = model.HideOnCatalog,
            };
        }

        /// <summary>
        /// The address of the picture, or null when the notebook has none. Another picture has another address.
        /// </summary>
        public static string GetPictureUrl(this Notebook entity)
        {
            return string.IsNullOrEmpty(entity.PictureId) ? null : $"/notebooks/picture/{entity.Id}/{entity.PictureId}";
        }

        public static NotebookListModel ToListModel(this Notebook entity, IList<NotebookListModel> children, int noteCount)
        {
            return new NotebookListModel()
            {
                Id = entity.Id,
                Name = entity.Name,
                Description = entity.Description,
                Pinned = entity.Pinned,
                NavigationExpanded = entity.NavigationExpanded,
                IsInbox = entity.IsInbox,
                PictureUrl = entity.GetPictureUrl(),
                ////ParentNotebookId = entity.ParentNotebookId,
                ////PictureId = entity.PictureId,
                ////PageSize = entity.PageSize,
                ////ShowOnHomePage = entity.ShowOnHomePage,
                ////FeaturedNotesOnHomePage = entity.FeaturedNotesOnHomePage,
                ////ShowOnSearchBox = entity.ShowOnSearchBox,
                ////SearchBoxDisplayOrder = entity.SearchBoxDisplayOrder,
                DisplayOrder = entity.DisplayOrder,
                ////Flag = entity.Flag,
                ////FlagStyle = entity.FlagStyle,
                Icon = entity.Icon,
                ////DefaultSort = entity.DefaultSort,
                ////HideOnCatalog = entity.HideOnCatalog,
                Children = children,
                NoteCount = noteCount,
            };
        }

        public static NotebookUpdateModel ToUpdateModel(this Notebook entity)
        {
            return new NotebookUpdateModel()
            {
                Id = entity.Id,
                Name = entity.Name,
                Description = entity.Description,
                ParentNotebookId = entity.ParentNotebookId,
                PictureId = entity.PictureId,
                PageSize = entity.PageSize,
                Pinned = entity.Pinned,
                NavigationExpanded = entity.NavigationExpanded,
                ////FeaturedNotesOnHomePage = entity.FeaturedNotesOnHomePage,
                ////ShowOnSearchBox = entity.ShowOnSearchBox,
                ////SearchBoxDisplayOrder = entity.SearchBoxDisplayOrder,
                DisplayOrder = entity.DisplayOrder,
                ////Flag = entity.Flag,
                ////FlagStyle = entity.FlagStyle,
                Icon = entity.Icon,
                DefaultSort = entity.DefaultSort,
                ////HideOnCatalog = entity.HideOnCatalog,
            };
        }
    }
}
