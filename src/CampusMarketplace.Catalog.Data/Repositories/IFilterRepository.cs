using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Enums;

namespace CampusMarketplace.Catalog.Data.Repositories
{
    public interface IFilterRepository
    {
        Task<List<FilterOption>> GetActiveOptions(FilterOptionType type);
        Task<List<PriceRangePreset>> GetPriceRanges();
    }
}
