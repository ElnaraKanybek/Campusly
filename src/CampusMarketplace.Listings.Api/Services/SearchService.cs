using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Listings.Api.Clients;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.Api.Services
{
    public sealed class SearchService(ISearchRepository repository, ICatalogClient catalogClient) : ISearchService
    {
        public async Task<PagedResult<Listing>> Search(SearchListingsRequest request)
        {
            var sort = SearchRules.NormalizeSort(request.Sort);
            SearchRules.Validate(request.Page, request.PageSize);

            var query = new SearchQuery
            {
                Terms = SearchRules.SplitTerms(request.Q),
                Sort = sort,
                Page = request.Page,
                PageSize = request.PageSize
            };

            var hasFilters = request.MinPrice is not null || request.MaxPrice is not null || request.CategoryId is not null
                || !string.IsNullOrWhiteSpace(request.Condition) || !string.IsNullOrWhiteSpace(request.Campus);

            if (hasFilters)
            {
                var criteria = new FilterValidationRequestDto(request.MinPrice, request.MaxPrice, request.Condition, request.CategoryId, request.Campus);
                var validation = await catalogClient.ValidateFilters(criteria);
                if (!validation.IsValid)
                {
                    throw new FilterValidationFailedException(validation.Errors);
                }

                var normalized = validation.Normalized ?? criteria;
                query.MinPrice = normalized.MinPrice;
                query.MaxPrice = normalized.MaxPrice;
                query.Condition = Enum.TryParse<ItemCondition>(normalized.Condition, out var condition) ? condition : null;
                query.CategoryId = normalized.CategoryId;
                query.Campus = normalized.Campus;
            }

            return await repository.Search(query);
        }
    }
}
