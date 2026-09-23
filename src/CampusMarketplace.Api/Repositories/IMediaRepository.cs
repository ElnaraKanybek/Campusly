using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IMediaRepository
    {
        Task<List<MediaAsset>> GetByListing(Guid listingId);
        Task<MediaAsset?> GetById(Guid id);
        Task<int> CountForListing(Guid listingId);
        Task<int> MaxDisplayOrder(Guid listingId);
        Task Add(MediaAsset asset);
        Task UpdateRange(List<MediaAsset> assets);
        Task Delete(MediaAsset asset);
    }
}
