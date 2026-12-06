using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public interface IInventoryRepository
    {
        Task<ItemAvailability?> GetById(Guid listingId);
        Task<List<ItemAvailability>> GetByIds(List<Guid> listingIds);
        Task<List<AvailabilityHistory>> GetHistory(Guid listingId);
        Task Add(ItemAvailability item, AvailabilityHistory? history);
        Task Update(ItemAvailability item, List<AvailabilityHistory> history);
        Task Reload(ItemAvailability item);
        Task Delete(ItemAvailability item);
    }
}
