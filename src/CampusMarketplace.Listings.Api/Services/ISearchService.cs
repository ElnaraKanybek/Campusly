using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Domain.Entities;

namespace CampusMarketplace.Listings.Api.Services
{
    public interface ISearchService
    {
        Task<PagedResult<Listing>> Search(SearchListingsRequest request);
    }
}
