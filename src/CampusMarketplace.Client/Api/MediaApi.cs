using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IMediaApi
    {
        Task<ApiResult<List<MediaItem>>> GetByListing(Guid listingId);
    }

    public sealed class MediaApi(ApiClient client) : IMediaApi
    {
        public Task<ApiResult<List<MediaItem>>> GetByListing(Guid listingId)
        {
            return client.GetResult<List<MediaItem>>($"api/media/listings/{listingId}");
        }
    }
}
