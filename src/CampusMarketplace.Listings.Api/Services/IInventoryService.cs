using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Api.Services
{
    public interface IInventoryService
    {
        Task<ItemAvailability?> GetById(Guid listingId);
        Task<List<ItemAvailability>> GetBatch(BatchAvailabilityRequest request);
        Task<List<AvailabilityHistory>?> History(Guid listingId);
        Task<ItemAvailability> Create(CreateAvailabilityRequest request);
        Task<ItemAvailability> CreateForListing(Guid listingId, Guid sellerId);
        Task<ItemAvailability?> Reserve(Guid listingId, ReserveRequest request);
        Task<ItemAvailability?> Release(Guid listingId);
        Task<ItemAvailability?> Sell(Guid listingId);
        Task<bool> Delete(Guid listingId);
    }
}
