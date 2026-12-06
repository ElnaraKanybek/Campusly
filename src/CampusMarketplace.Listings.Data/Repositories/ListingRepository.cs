using CampusMarketplace.Listings.Data.Context;
using CampusMarketplace.Listings.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public sealed class ListingRepository(ListingsDbContext context) : IListingRepository
    {
        public async Task<List<Listing>> GetAll(Guid? sellerId, int? categoryId, string? campus)
        {
            var query = context.Listings.AsNoTracking();

            if (sellerId is not null)
            {
                query = query.Where(l => l.SellerId == sellerId);
            }

            if (categoryId is not null)
            {
                query = query.Where(l => l.CategoryId == categoryId);
            }

            if (!string.IsNullOrWhiteSpace(campus))
            {
                var trimmedCampus = campus.Trim();
                query = query.Where(l => l.Campus == trimmedCampus);
            }

            return await query.OrderByDescending(l => l.CreatedAt).ToListAsync();
        }

        public async Task<Listing?> GetById(Guid id)
        {
            return await context.Listings.FirstOrDefaultAsync(l => l.Id == id);
        }

        public async Task Add(Listing listing)
        {
            context.Listings.Add(listing);
            await context.SaveChangesAsync();
        }

        public async Task Update(Listing listing)
        {
            context.Listings.Update(listing);
            await context.SaveChangesAsync();
        }
    }
}
