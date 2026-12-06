using CampusMarketplace.Catalog.Data.Context;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Catalog.Data.Repositories
{
    public sealed class FilterRepository(CatalogDbContext context) : IFilterRepository
    {
        public async Task<List<FilterOption>> GetActiveOptions(FilterOptionType type)
        {
            return await context.FilterOptions.AsNoTracking()
                .Where(o => o.Type == type && o.IsActive)
                .OrderBy(o => o.SortOrder)
                .ToListAsync();
        }

        public async Task<List<PriceRangePreset>> GetPriceRanges()
        {
            return await context.PriceRanges.AsNoTracking()
                .OrderBy(p => p.SortOrder)
                .ToListAsync();
        }
    }
}
