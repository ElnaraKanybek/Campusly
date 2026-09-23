using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface ISearchRepository
    {
        Task<PagedResult<Listing>> Search(SearchQuery query);
    }
}
