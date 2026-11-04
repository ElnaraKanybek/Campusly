using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface IInventoryService
    {
        Task<ItemAvailability?> GetById(Guid listingId);
        Task<List<ItemAvailability>> GetBatch(BatchAvailabilityRequest request);
        Task<List<AvailabilityHistory>?> History(Guid listingId);
        Task<ItemAvailability> Create(CreateAvailabilityRequest request);
        Task<ItemAvailability?> Reserve(Guid listingId, ReserveRequest request);
        Task<ItemAvailability?> Release(Guid listingId, StatusChangeRequest request);
        Task<ItemAvailability?> Sell(Guid listingId, StatusChangeRequest request);
        Task<bool> Delete(Guid listingId);
    }
}
