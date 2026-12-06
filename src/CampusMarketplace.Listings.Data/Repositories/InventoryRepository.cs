using CampusMarketplace.Listings.Data.Context;
using CampusMarketplace.Listings.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public sealed class InventoryRepository(ListingsDbContext context) : IInventoryRepository
    {
        public async Task<ItemAvailability?> GetById(Guid listingId)
        {
            return await context.Availabilities.FirstOrDefaultAsync(a => a.ListingId == listingId);
        }

        public async Task<List<ItemAvailability>> GetByIds(List<Guid> listingIds)
        {
            return await context.Availabilities.Where(a => listingIds.Contains(a.ListingId)).ToListAsync();
        }

        public async Task<List<AvailabilityHistory>> GetHistory(Guid listingId)
        {
            return await context.AvailabilityHistory.AsNoTracking()
                .Where(h => h.ListingId == listingId)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();
        }

        public async Task Add(ItemAvailability item, AvailabilityHistory? history)
        {
            context.Availabilities.Add(item);
            if (history is not null)
            {
                context.AvailabilityHistory.Add(history);
            }

            await context.SaveChangesAsync();
        }

        public async Task Update(ItemAvailability item, List<AvailabilityHistory> history)
        {
            context.Availabilities.Update(item);
            context.AvailabilityHistory.AddRange(history);
            await context.SaveChangesAsync();
        }

        public async Task Reload(ItemAvailability item)
        {
            foreach (var entry in context.ChangeTracker.Entries<AvailabilityHistory>().Where(e => e.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }

            await context.Entry(item).ReloadAsync();
        }

        public async Task Delete(ItemAvailability item)
        {
            context.AvailabilityHistory.RemoveRange(context.AvailabilityHistory.Where(h => h.ListingId == item.ListingId));
            context.Availabilities.Remove(item);
            await context.SaveChangesAsync();
        }
    }
}
