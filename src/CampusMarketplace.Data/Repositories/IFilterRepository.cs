using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;

namespace CampusMarketplace.Data.Repositories
{
    public interface IFilterRepository
    {
        Task<List<FilterOption>> GetActiveOptions(FilterOptionType type);
        Task<List<PriceRangePreset>> GetPriceRanges();
    }
}
