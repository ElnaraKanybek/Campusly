using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public interface ISearchRepository
    {
        Task<PagedResult<Listing>> Search(SearchQuery query);
    }
}
