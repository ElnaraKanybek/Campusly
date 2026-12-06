using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Enums;
using CampusMarketplace.Catalog.Domain.Services;

namespace CampusMarketplace.Catalog.Api.Services
{
    public sealed class FilterService(IFilterRepository repository, ICategoryService categoryService) : IFilterService
    {
        public async Task<FilterOptions> GetOptions()
        {
            return new FilterOptions
            {
                Conditions = await repository.GetActiveOptions(FilterOptionType.Condition),
                Campuses = await repository.GetActiveOptions(FilterOptionType.Campus),
                PriceRanges = await repository.GetPriceRanges(),
                Categories = await categoryService.GetAll(includeInactive: false)
            };
        }

        public Task<List<FilterOption>> GetConditions()
        {
            return repository.GetActiveOptions(FilterOptionType.Condition);
        }

        public Task<List<FilterOption>> GetCampuses()
        {
            return repository.GetActiveOptions(FilterOptionType.Campus);
        }

        public Task<List<PriceRangePreset>> GetPriceRanges()
        {
            return repository.GetPriceRanges();
        }

        public async Task<FilterValidationResult> ValidateCriteria(FilterCriteriaRequest request)
        {
            var result = new FilterValidationResult();
            (result.MinPrice, result.MaxPrice) = FilterRules.ValidatePrices(request.MinPrice, request.MaxPrice, result.Errors);

            if (FilterRules.IsSet(request.Condition))
            {
                result.Condition = await NormalizeOption(FilterOptionType.Condition, "Condition", request.Condition, result.Errors);
            }

            if (FilterRules.IsSet(request.Campus))
            {
                result.Campus = await NormalizeOption(FilterOptionType.Campus, "Campus", request.Campus, result.Errors);
            }

            if (request.CategoryId is not null)
            {
                var category = await categoryService.GetById(request.CategoryId.Value);
                if (category is { IsActive: true })
                {
                    result.CategoryId = category.Id;
                }
                else
                {
                    result.Errors.Add($"Category {request.CategoryId} does not exist or is inactive.");
                }
            }

            return result;
        }

        private async Task<string?> NormalizeOption(FilterOptionType type, string field, string value, List<string> errors)
        {
            var allowed = (await repository.GetActiveOptions(type)).Select(o => o.Value).ToList();
            var normalized = FilterRules.Normalize(allowed, value);
            if (normalized is null)
            {
                errors.Add($"{field} '{value.Trim()}' is not valid. Allowed: {string.Join(", ", allowed)}.");
            }

            return normalized;
        }
    }
}
