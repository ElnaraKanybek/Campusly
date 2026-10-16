using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;

namespace CampusMarketplace.Api.Services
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

            if (request.MinPrice is < 0)
            {
                result.Errors.Add("MinPrice cannot be negative.");
            }
            else
            {
                result.MinPrice = request.MinPrice;
            }

            if (request.MaxPrice is < 0)
            {
                result.Errors.Add("MaxPrice cannot be negative.");
            }
            else
            {
                result.MaxPrice = request.MaxPrice;
            }

            if (result.MinPrice is not null && result.MaxPrice is not null && result.MinPrice > result.MaxPrice)
            {
                result.Errors.Add("MinPrice cannot be greater than MaxPrice.");
            }

            if (!string.IsNullOrWhiteSpace(request.Condition))
            {
                var conditions = await repository.GetActiveOptions(FilterOptionType.Condition);
                result.Condition = MatchOption(conditions, request.Condition);
                if (result.Condition is null)
                {
                    result.Errors.Add($"Condition '{request.Condition.Trim()}' is not valid. Allowed: {string.Join(", ", conditions.Select(o => o.Value))}.");
                }
            }

            if (!string.IsNullOrWhiteSpace(request.Campus))
            {
                var campuses = await repository.GetActiveOptions(FilterOptionType.Campus);
                result.Campus = MatchOption(campuses, request.Campus);
                if (result.Campus is null)
                {
                    result.Errors.Add($"Campus '{request.Campus.Trim()}' is not valid. Allowed: {string.Join(", ", campuses.Select(o => o.Value))}.");
                }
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

        private static string? MatchOption(List<FilterOption> options, string value)
        {
            var trimmed = value.Trim();
            return options.FirstOrDefault(o => string.Equals(o.Value, trimmed, StringComparison.OrdinalIgnoreCase))?.Value;
        }
    }
}
