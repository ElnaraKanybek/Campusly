using CampusMarketplace.Data.Context;
using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Data.Repositories
{
    public sealed class MediaRepository(CampusMarketplaceDbContext context) : IMediaRepository
    {
        public async Task<List<MediaAsset>> GetByListing(Guid listingId)
        {
            return await context.MediaAssets.AsNoTracking()
                .Where(m => m.ListingId == listingId)
                .OrderBy(m => m.DisplayOrder)
                .ToListAsync();
        }

        public async Task<MediaAsset?> GetById(Guid id)
        {
            return await context.MediaAssets.FirstOrDefaultAsync(m => m.Id == id);
        }

        public async Task<int> CountForListing(Guid listingId)
        {
            return await context.MediaAssets.CountAsync(m => m.ListingId == listingId);
        }

        public async Task<int> MaxDisplayOrder(Guid listingId)
        {
            return await context.MediaAssets
                .Where(m => m.ListingId == listingId)
                .MaxAsync(m => (int?)m.DisplayOrder) ?? 0;
        }

        public async Task Add(MediaAsset asset)
        {
            context.MediaAssets.Add(asset);
            await context.SaveChangesAsync();
        }

        public async Task UpdateRange(List<MediaAsset> assets)
        {
            context.MediaAssets.UpdateRange(assets);
            await context.SaveChangesAsync();
        }

        public async Task Delete(MediaAsset asset)
        {
            context.MediaAssets.Remove(asset);
            await context.SaveChangesAsync();
        }
    }
}
