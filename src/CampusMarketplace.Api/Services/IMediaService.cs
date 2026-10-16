using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface IMediaService
    {
        Task<List<MediaAsset>> GetByListing(Guid listingId);
        Task<MediaAsset?> GetById(Guid id);
        Task<MediaContent?> OpenContent(Guid id);
        Task<MediaAsset> Upload(Guid listingId, Guid uploadedByUserId, IFormFile file);
        Task<List<MediaAsset>> Reorder(Guid listingId, ReorderRequest request);
        Task<bool> Delete(Guid id);
    }
}
