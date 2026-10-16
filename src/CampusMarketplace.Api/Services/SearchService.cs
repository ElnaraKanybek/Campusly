using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.Api.Services
{
    public sealed class SearchService(ISearchRepository repository, IFilterService filterService) : ISearchService
    {
        public async Task<PagedResult<Listing>> Search(SearchListingsRequest request)
        {
            var sort = SearchRules.NormalizeSort(request.Sort);
            SearchRules.Validate(sort, request.Page, request.PageSize);

            var query = new SearchQuery
            {
                Terms = (request.Q ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList(),
                Sort = sort,
                Page = request.Page,
                PageSize = request.PageSize
            };

            var hasFilters = request.MinPrice is not null || request.MaxPrice is not null || request.CategoryId is not null
                || !string.IsNullOrWhiteSpace(request.Condition) || !string.IsNullOrWhiteSpace(request.Campus);

            if (hasFilters)
            {
                var criteria = new FilterCriteriaRequest(request.MinPrice, request.MaxPrice, request.Condition, request.CategoryId, request.Campus);
                var validation = await filterService.ValidateCriteria(criteria);
                if (!validation.IsValid)
                {
                    throw new FilterValidationFailedException(validation.Errors);
                }

                query.MinPrice = validation.MinPrice;
                query.MaxPrice = validation.MaxPrice;
                query.Condition = Enum.TryParse<ItemCondition>(validation.Condition, out var condition) ? condition : null;
                query.CategoryId = validation.CategoryId;
                query.Campus = validation.Campus;
            }

            return await repository.Search(query);
        }
    }
}
