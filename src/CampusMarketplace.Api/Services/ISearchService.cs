using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Services
{
    public interface ISearchService
    {
        Task<PagedResult<Listing>> Search(SearchListingsRequest request);
    }
}
