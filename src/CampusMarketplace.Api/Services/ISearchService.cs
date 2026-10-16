using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface ISearchService
    {
        Task<PagedResult<Listing>> Search(SearchListingsRequest request);
    }
}
