using ForeverNote.Core;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Queries.Models.Catalog;
using MediatR;
using MongoDB.Driver;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Queries.Handlers.Catalog
{
    public class GetSearchNotesQueryHandler : IRequestHandler<GetSearchNotesQuery, (IPagedList<Note> notes, IList<string> filterableSpecificationAttributeOptionIds)>
    {

        private readonly IRepository<Note> _noteRepository;
        ////private readonly ISpecificationAttributeService _specificationAttributeService;
        ////private readonly CatalogSettings _catalogSettings;

        public GetSearchNotesQueryHandler(
            IRepository<Note> noteRepository////,
            ////ISpecificationAttributeService specificationAttributeService,
            ////CatalogSettings catalogSettings
        )
        {
            _noteRepository = noteRepository;
            ////_specificationAttributeService = specificationAttributeService;
            ////_catalogSettings = catalogSettings;
        }

        public async Task<(IPagedList<Note> notes, IList<string> filterableSpecificationAttributeOptionIds)>
            Handle(GetSearchNotesQuery request, CancellationToken cancellationToken)
        {
            var filterableSpecificationAttributeOptionIds = new List<string>();

            //validate "categoryIds" parameter
            if (request.NotebookIds != null && request.NotebookIds.Contains(""))
                _ = request.NotebookIds.Remove("");

            #region Search notes

            //notes
            var query = from p in _noteRepository.Table
                        select p;

            query = FilterQueryable(request, query);

            var querySpecification = query;

            //search by specs
            ////if (request.FilteredSpecs != null && request.FilteredSpecs.Any())
            ////{
            ////    var spec = new HashSet<string>();
            ////    Dictionary<string, List<string>> dictionary = new Dictionary<string, List<string>>();
            ////    foreach (var key in request.FilteredSpecs)
            ////    {
            ////        var specification = await _specificationAttributeService.GetSpecificationAttributeByOptionId(key);
            ////        if (specification == null) continue;
            ////        spec.Add(specification.Id);
            ////        if (!dictionary.ContainsKey(specification.Id))
            ////        {
            ////            //add
            ////            dictionary.Add(specification.Id, new List<string>());
            ////            querySpecification = querySpecification.Where(x =>
            ////                x.NoteSpecificationAttributes.Any(y =>
            ////                    y.SpecificationAttributeId == specification.Id && y.AllowFiltering));
            ////        }

            ////        dictionary[specification.Id].Add(key);
            ////    }

            ////    foreach (var item in dictionary)
            ////    {
            ////        query = query.Where(x => x.NoteSpecificationAttributes.Any(y =>
            ////            y.SpecificationAttributeId == item.Key && y.AllowFiltering
            ////                                                   && item.Value.Contains(
            ////                                                       y.SpecificationAttributeOptionId)));
            ////    }
            ////}

            ////if (request.SpecificationOptions != null && request.SpecificationOptions.Any())
            ////{
            ////    query = query.Where(x => x.NoteSpecificationAttributes.Any(y =>
            ////        request.SpecificationOptions.Contains(y.SpecificationAttributeOptionId)));
            ////}

            query = OrderByQueryable(request, query);

            var notes = await PagedList<Note>.Create(query, request.PageIndex, request.PageSize);

            ////if (!request.LoadFilterableSpecificationAttributeOptionIds ||
            ////    _catalogSettings.IgnoreFilterableSpecAttributeOption)
            ////    return (notes, filterableSpecificationAttributeOptionIds);
            ////{
            ////    var filterSpecExists =
            ////        querySpecification.Where(x => x.NoteSpecificationAttributes.Any(x => x.AllowFiltering));

            ////    var spec = from p in filterSpecExists
            ////               from item in p.NoteSpecificationAttributes
            ////               select item;

            ////    var groupQuerySpec = spec.Where(x => x.AllowFiltering).GroupBy(x =>
            ////        new { SpecificationAttributeOptionId = x.SpecificationAttributeOptionId }).ToList();
            ////    IList<string> specification =
            ////        groupQuerySpec.Select(item => item.Key.SpecificationAttributeOptionId).ToList();

            ////    filterableSpecificationAttributeOptionIds = specification.ToList();
            ////}

            return (notes, filterableSpecificationAttributeOptionIds);

            #endregion
        }

        private IQueryable<Note> FilterQueryable(GetSearchNotesQuery request, IQueryable<Note> query)
        {
            //category filtering
            if (request.NotebookIds != null && request.NotebookIds.Any())
            {
                if (request.FeaturedNotes.HasValue)
                {
                    query = query.Where(x => x.NoteNotebooks.Any(y => request.NotebookIds.Contains(y.NotebookId)
                                                                          && y.IsFeaturedNote ==
                                                                          request.FeaturedNotes));
                }
                else
                {
                    query = query.Where(x => x.NoteNotebooks.Any(y => request.NotebookIds.Contains(y.NotebookId)));
                }
            }

            //TODO: Pinned
            ////if (request.ShowOnHomePage.HasValue)
            ////{
            ////    query = query.Where(p => p.ShowOnHomePage == request.ShowOnHomePage.Value);
            ////}

            var nowUtc = DateTime.UtcNow;
            
            if (request.MarkedAsNewOnly)
            {
                query = query.Where(p => p.MarkAsNew);
                query = query.Where(p =>
                    (!p.MarkAsNewStartDateTimeUtc.HasValue || p.MarkAsNewStartDateTimeUtc.Value < nowUtc) &&
                    (!p.MarkAsNewEndDateTimeUtc.HasValue || p.MarkAsNewEndDateTimeUtc.Value > nowUtc));
            }

            //searching by keyword
            if (!string.IsNullOrWhiteSpace(request.Keywords))
            {
                if (!request.SearchDescriptions)
                    query = query.Where(p =>
                        p.Name.ToLower().Contains(request.Keywords.ToLower())
                        ||
                        p.Locales.Any(x =>
                            x.LocaleKey == "Name" && x.LocaleValue != null &&
                            x.LocaleValue.ToLower().Contains(request.Keywords.ToLower()))
                    );
                else
                {
                    query = query.Where(p =>
                        (p.Name != null && p.Name.ToLower().Contains(request.Keywords.ToLower()))
                        ||
                        (p.ShortDescription != null &&
                         p.ShortDescription.ToLower().Contains(request.Keywords.ToLower()))
                        ||
                        (p.FullDescription != null && p.FullDescription.ToLower().Contains(request.Keywords.ToLower()))
                        ||
                        p.Locales.Any(x =>
                            x.LocaleValue != null && x.LocaleValue.ToLower().Contains(request.Keywords.ToLower()))
                    );
                }
            }

            //tag filtering
            if (!string.IsNullOrEmpty(request.NoteTag))
            {
                query = query.Where(x => x.NoteTags.Any(y => y == request.NoteTag));
            }

            return query;
        }

        private IQueryable<Note> OrderByQueryable(GetSearchNotesQuery request, IQueryable<Note> query)
        {
            switch (request.OrderBy)
            {
                case NoteSortingEnum.Position when request.NotebookIds != null && request.NotebookIds.Any():
                    //category position
                    query = query.OrderBy(x => x.DisplayOrderNotebook);
                    break;
                ////case NoteSortingEnum.Position when !string.IsNullOrEmpty(request.BrandId):
                ////    //brand position
                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenBy(x => x.DisplayOrderBrand)
                ////        : query.OrderBy(x => x.DisplayOrderBrand);
                ////    break;
                ////case NoteSortingEnum.Position when !string.IsNullOrEmpty(request.CollectionId):
                ////    //collection position
                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenBy(x => x.DisplayOrderCollection)
                ////        : query.OrderBy(x => x.DisplayOrderCollection);
                ////    break;
                case NoteSortingEnum.Position:
                    //otherwise sort by name
                    query = query.OrderBy(x => x.Name);
                    break;
                case NoteSortingEnum.NameAsc:
                    //Name: A to Z
                    query = query.OrderBy(x => x.Name);
                    break;
                case NoteSortingEnum.NameDesc:
                    //Name: Z to A
                    query = query.OrderByDescending(x => x.Name);
                    break;
                ////case NoteSortingEnum.PriceAsc:
                ////    //Price: Low to High
                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenBy(x => x.Price)
                ////        : query.OrderBy(x => x.Price);
                ////    break;
                ////case NoteSortingEnum.PriceDesc:
                ////    //Price: High to Low
                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenByDescending(x => x.Price)
                ////        : query.OrderByDescending(x => x.Price);
                ////    break;
                case NoteSortingEnum.CreatedOn:
                    //creation date
                    query = query.OrderBy(x => x.CreatedOnUtc);
                    break;
                case NoteSortingEnum.OnSale:
                    //on sale
                    query = query.OrderBy(x => x.OnSale);

                    query = query.OrderBy(x => x.OnSale);
                    break;
                case NoteSortingEnum.MostViewed:
                    //most viewed
                    query = query.OrderByDescending(x => x.Viewed);
                    break;
                ////case NoteSortingEnum.BestSellers:
                ////    //best seller
                ////    query = query.OrderByDescending(x => x.Sold);

                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenByDescending(x => x.Sold)
                ////        : query.OrderByDescending(x => x.Sold);
                ////    break;
                ////case NoteSortingEnum.Rating:
                ////    //most viewed
                ////    query = _catalogSettings.SortingByAvailability
                ////        ? query.OrderBy(x => x.LowStock).ThenByDescending(x => x.AvgRating)
                ////        : query.OrderByDescending(x => x.AvgRating).ThenByDescending(x => x.ApprovedTotalReviews);
                ////    break;
            }

            return query;
        }
    }
}
