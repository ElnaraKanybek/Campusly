using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Api.Services
{
    public interface IListingService
    {
        Task<List<Listing>> GetAll(Guid? sellerId, int? categoryId, string? campus);
        Task<Listing?> GetById(Guid id);
        Task<Listing> Create(CreateListingRequest request);
        Task<Listing?> Update(Guid id, UpdateListingRequest request);
        Task<bool> Delete(Guid id);
    }
}
