using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface IFilterService
    {
        Task<FilterOptions> GetOptions();
        Task<List<FilterOption>> GetConditions();
        Task<List<FilterOption>> GetCampuses();
        Task<List<PriceRangePreset>> GetPriceRanges();
        Task<FilterValidationResult> ValidateCriteria(FilterCriteriaRequest request);
    }
}
