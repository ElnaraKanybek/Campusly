using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Models;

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
