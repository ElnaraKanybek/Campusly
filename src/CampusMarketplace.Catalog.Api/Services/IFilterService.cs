using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Domain.Entities;

namespace CampusMarketplace.Catalog.Api.Services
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
