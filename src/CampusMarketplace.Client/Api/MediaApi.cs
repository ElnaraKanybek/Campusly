using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IMediaApi
    {
        Task<ApiResult<List<MediaItem>>> GetByListing(Guid listingId);

        Task<ApiResult<MediaItem>> Upload(Guid listingId, string fileName, string contentType, Stream content);

        Task<ApiResult<List<MediaItem>>> Reorder(Guid listingId, IEnumerable<Guid> orderedIds);

        Task<ApiResult<object>> Delete(Guid id);
    }

    public sealed class MediaApi(ApiClient client) : IMediaApi
    {
        public Task<ApiResult<List<MediaItem>>> GetByListing(Guid listingId)
        {
            return client.GetResult<List<MediaItem>>($"api/media/listings/{listingId}");
        }

        public Task<ApiResult<MediaItem>> Upload(Guid listingId, string fileName, string contentType, Stream content)
        {
            return client.PostFileResult<MediaItem>($"api/media/listings/{listingId}", fileName, contentType, content);
        }

        public Task<ApiResult<List<MediaItem>>> Reorder(Guid listingId, IEnumerable<Guid> orderedIds)
        {
            return client.PutResult<ReorderBody, List<MediaItem>>($"api/media/listings/{listingId}/order", new ReorderBody(orderedIds.ToList()));
        }

        public Task<ApiResult<object>> Delete(Guid id)
        {
            return client.DeleteResult($"api/media/{id}");
        }
    }
}
