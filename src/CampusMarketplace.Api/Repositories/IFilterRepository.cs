using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IFilterRepository
    {
        Task<List<FilterOption>> GetActiveOptions(FilterOptionType type);
        Task<List<PriceRangePreset>> GetPriceRanges();
    }
}
