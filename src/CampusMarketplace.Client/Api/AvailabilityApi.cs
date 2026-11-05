using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    // Read-only and public: My Listings uses it to tell which listings are already sold.
    public interface IAvailabilityApi
    {
        Task<ApiResult<List<AvailabilityItem>>> GetBatch(IEnumerable<Guid> listingIds);
    }

    public sealed class AvailabilityApi(ApiClient client) : IAvailabilityApi
    {
        public Task<ApiResult<List<AvailabilityItem>>> GetBatch(IEnumerable<Guid> listingIds)
        {
            return client.PostResult<BatchAvailabilityBody, List<AvailabilityItem>>("api/inventory/batch", new BatchAvailabilityBody(listingIds.ToList()));
        }
    }
}
