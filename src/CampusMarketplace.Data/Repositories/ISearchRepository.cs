using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Data.Repositories
{
    public interface ISearchRepository
    {
        Task<PagedResult<Listing>> Search(SearchQuery query);
    }
}
