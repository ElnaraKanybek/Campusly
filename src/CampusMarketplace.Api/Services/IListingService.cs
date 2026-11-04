using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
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
