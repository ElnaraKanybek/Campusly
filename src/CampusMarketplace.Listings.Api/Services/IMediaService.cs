using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Api.Services
{
    public interface IMediaService
    {
        Task<List<MediaAsset>> GetByListing(Guid listingId);
        Task<MediaAsset?> GetById(Guid id);
        Task<MediaContent?> OpenContent(Guid id);
        Task<MediaAsset> Upload(Guid listingId, IFormFile file);
        Task<List<MediaAsset>> Reorder(Guid listingId, ReorderRequest request);
        Task<bool> Delete(Guid id);
    }
}
