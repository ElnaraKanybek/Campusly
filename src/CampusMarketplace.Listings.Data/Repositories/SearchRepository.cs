using CampusMarketplace.Listings.Data.Context;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public sealed class SearchRepository(ListingsDbContext context) : ISearchRepository
    {
        public async Task<PagedResult<Listing>> Search(SearchQuery query)
        {
            var listings = context.Listings.AsNoTracking();

            foreach (var term in query.Terms)
            {
                var lowerTerm = term.ToLower();
                listings = listings.Where(l => l.Title.ToLower().Contains(lowerTerm) || l.Description.ToLower().Contains(lowerTerm));
            }

            if (query.MinPrice is not null)
            {
                listings = listings.Where(l => l.Price >= query.MinPrice);
            }

            if (query.MaxPrice is not null)
            {
                listings = listings.Where(l => l.Price <= query.MaxPrice);
            }

            if (query.Condition is not null)
            {
                listings = listings.Where(l => l.Condition == query.Condition);
            }

            if (query.CategoryId is not null)
            {
                listings = listings.Where(l => l.CategoryId == query.CategoryId);
            }

            if (query.Campus is not null)
            {
                listings = listings.Where(l => l.Campus == query.Campus);
            }

            listings = query.Sort switch
            {
                "price_asc" => listings.OrderBy(l => l.Price).ThenByDescending(l => l.CreatedAt),
                "price_desc" => listings.OrderByDescending(l => l.Price).ThenByDescending(l => l.CreatedAt),
                _ => listings.OrderByDescending(l => l.CreatedAt)
            };

            var totalCount = await listings.CountAsync();
            var offset = SearchRules.Offset(query.Page, query.PageSize);
            var items = offset > int.MaxValue
                ? []
                : await listings.Skip((int)offset).Take(query.PageSize).ToListAsync();

            return new PagedResult<Listing>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount,
                TotalPages = SearchRules.TotalPages(totalCount, query.PageSize)
            };
        }
    }
}
