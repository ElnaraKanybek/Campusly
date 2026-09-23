using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;

namespace CampusMarketplace.Api.Services
{
    public sealed class SearchService(ISearchRepository repository, IFilterService filterService) : ISearchService
    {
        private static readonly string[] SortOptions = ["newest", "price_asc", "price_desc"];

        public async Task<PagedResult<Listing>> Search(SearchListingsRequest request)
        {
            var sort = string.IsNullOrWhiteSpace(request.Sort) ? "newest" : request.Sort.Trim().ToLowerInvariant();
            Validate(sort, request.Page, request.PageSize);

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

        private static void Validate(string sort, int page, int pageSize)
        {
            if (!SortOptions.Contains(sort))
            {
                throw new InvalidOperationException($"Sort '{sort}' is not valid. Allowed: {string.Join(", ", SortOptions)}.");
            }

            if (page < 1)
            {
                throw new InvalidOperationException("Page must be 1 or greater.");
            }

            if (pageSize < 1 || pageSize > 50)
            {
                throw new InvalidOperationException("PageSize must be between 1 and 50.");
            }
        }
    }
}
