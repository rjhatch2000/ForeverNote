using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Models.Notes;

namespace ForeverNote.Core.Models.Extensions
{
    public static class NoteExtensions
    {
        public static Note ToEntity(this NoteCreateModel model)
        {
            return new Note()
            {
                //Id = model.Id,
                Title = model.Title,
                Body = model.Body,
                BodyIsHtml = model.BodyIsHtml,
                NotebookId = model.NotebookId,
            };
        }

        public static Note ToEntity(this NoteUpdateModel model)
        {
            return new Note()
            {
                Id = model.Id,
                Title = model.Title,
                NotebookId = model.NotebookId,
                Body = model.Body,
                BodyIsHtml = model.BodyIsHtml ?? false,
                IsDeleted = model.IsDeleted,
                AdminComment = model.AdminComment,
                ShowOnHomePage = model.ShowOnHomePage,
                LastViewedOn = model.LastViewedOn,
                SubjectToAcl = model.SubjectToAcl,
                ExternalId = model.ExternalId,
                IsRecurring = model.IsRecurring,
                RecurringCycleLength = model.RecurringCycleLength,
                RecurringCyclePeriodId = model.RecurringCyclePeriodId,
                RecurringTotalCycles = model.RecurringTotalCycles,
                IncBothDate = model.IncBothDate,
                Interval = model.Interval,
                IntervalUnitId = model.IntervalUnitId,
                DeliveryDateId = model.DeliveryDateId,
                AllowBackInStockSubscriptions = model.AllowBackInStockSubscriptions,
                UnitId = model.UnitId,
                MarkAsNew = model.MarkAsNew,
                MarkAsNewStartDateTimeUtc = model.MarkAsNewStartDateTimeUtc,
                MarkAsNewEndDateTimeUtc = model.MarkAsNewEndDateTimeUtc,
                DisplayOrder = model.DisplayOrder,
                DisplayOrderNotebook = model.DisplayOrderNotebook,
                Viewed = model.Viewed,
                OnSale = model.OnSale,
                Flag = model.Flag,
            };
        }

        public static NoteCardModel ToListModel(this Note entity)
        {
            return new NoteCardModel()
            {
                Id = entity.Id,
                Title = entity.Title,
                ShortBody = entity.ShortBody,
                CreatedOnUtc = entity.CreatedOnUtc,
                UpdatedOnUtc = entity.UpdatedOnUtc,
                ////ParentNoteId = entity.ParentNoteId,
                ////PictureId = entity.PictureId,
                ////PageSize = entity.PageSize,
                ////ShowOnHomePage = entity.ShowOnHomePage,
                ////FeaturedNotesOnHomePage = entity.FeaturedNotesOnHomePage,
                ////ShowOnSearchBox = entity.ShowOnSearchBox,
                ////SearchBoxDisplayOrder = entity.SearchBoxDisplayOrder,
                DisplayOrder = entity.DisplayOrder,
                ////Flag = entity.Flag,
                ////FlagStyle = entity.FlagStyle,
                ////Icon = entity.Icon,
                ////DefaultSort = entity.DefaultSort,
                ////HideOnCatalog = entity.HideOnCatalog,
                ////Children = children,
            };
        }

        public static NoteUpdateModel ToModel(this Note entity)
        {
            return new NoteUpdateModel()
            {
                Id = entity.Id,
                NotebookId = entity.NotebookId,
                Title = entity.Title,
                Body = entity.Body,
                BodyIsHtml = entity.BodyIsHtml,
                IsDeleted = entity.IsDeleted,
                AdminComment = entity.AdminComment,
                ShowOnHomePage = entity.ShowOnHomePage,
                LastViewedOn = entity.LastViewedOn,
                SubjectToAcl = entity.SubjectToAcl,
                ExternalId = entity.ExternalId,
                IsRecurring = entity.IsRecurring,
                RecurringCycleLength = entity.RecurringCycleLength,
                RecurringCyclePeriodId = entity.RecurringCyclePeriodId,
                RecurringTotalCycles = entity.RecurringTotalCycles,
                IncBothDate = entity.IncBothDate,
                Interval = entity.Interval,
                IntervalUnitId = entity.IntervalUnitId,
                DeliveryDateId = entity.DeliveryDateId,
                AllowBackInStockSubscriptions = entity.AllowBackInStockSubscriptions,
                UnitId = entity.UnitId,
                MarkAsNew = entity.MarkAsNew,
                MarkAsNewStartDateTimeUtc = entity.MarkAsNewStartDateTimeUtc,
                MarkAsNewEndDateTimeUtc = entity.MarkAsNewEndDateTimeUtc,
                DisplayOrder = entity.DisplayOrder,
                DisplayOrderNotebook = entity.DisplayOrderNotebook,
                Viewed = entity.Viewed,
                OnSale = entity.OnSale,
                Flag = entity.Flag,
            };
        }
    }
}
