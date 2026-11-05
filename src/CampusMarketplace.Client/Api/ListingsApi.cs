using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IListingsApi
    {
        Task<ApiResult<ListingItem>> Get(Guid id);
    }

    public sealed class ListingsApi(ApiClient client) : IListingsApi
    {
        public Task<ApiResult<ListingItem>> Get(Guid id)
        {
            return client.GetResult<ListingItem>($"api/listings/{id}");
        }
    }
}
