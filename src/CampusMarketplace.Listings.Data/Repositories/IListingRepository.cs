using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public interface IListingRepository
    {
        Task<List<Listing>> GetAll(Guid? sellerId, int? categoryId, string? campus);
        Task<Listing?> GetById(Guid id);
        Task Add(Listing listing);
        Task Update(Listing listing);
    }
}
