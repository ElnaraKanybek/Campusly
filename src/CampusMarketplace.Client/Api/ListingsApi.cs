using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IListingsApi
    {
        Task<ApiResult<ListingItem>> Get(Guid id);
        Task<ApiResult<List<ListingItem>>> GetBySeller(Guid sellerId);
        Task<ApiResult<ListingItem>> Create(CreateListingBody body);
        Task<ApiResult<ListingItem>> Update(Guid id, UpdateListingBody body);
        Task<ApiResult<object>> Delete(Guid id);
    }

    public sealed class ListingsApi(ApiClient client) : IListingsApi
    {
        public Task<ApiResult<ListingItem>> Get(Guid id)
        {
            return client.GetResult<ListingItem>($"api/listings/{id}");
        }

        public Task<ApiResult<List<ListingItem>>> GetBySeller(Guid sellerId)
        {
            return client.GetResult<List<ListingItem>>($"api/listings?sellerId={sellerId}");
        }

        public Task<ApiResult<ListingItem>> Create(CreateListingBody body)
        {
            return client.PostResult<CreateListingBody, ListingItem>("api/listings", body);
        }

        public Task<ApiResult<ListingItem>> Update(Guid id, UpdateListingBody body)
        {
            return client.PutResult<UpdateListingBody, ListingItem>($"api/listings/{id}", body);
        }

        public Task<ApiResult<object>> Delete(Guid id)
        {
            return client.DeleteResult($"api/listings/{id}");
        }
    }
}
