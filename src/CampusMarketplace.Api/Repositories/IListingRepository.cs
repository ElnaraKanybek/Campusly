using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IListingRepository
    {
        Task<List<Listing>> GetAll(Guid? sellerId, int? categoryId, string? campus);
        Task<Listing?> GetById(Guid id);
        Task Add(Listing listing);
        Task Update(Listing listing);
    }
}
