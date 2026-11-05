using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface ICategoriesApi
    {
        Task<ApiResult<List<CategoryItem>>> GetActive();
        Task<ApiResult<List<CategoryItem>>> GetAll();
        Task<ApiResult<CategoryItem>> Create(CreateCategoryBody body);
        Task<ApiResult<CategoryItem>> Update(int id, UpdateCategoryBody body);
        Task<ApiResult<object>> Retire(int id);
    }

    public sealed class CategoriesApi(ApiClient client) : ICategoriesApi
    {
        public Task<ApiResult<List<CategoryItem>>> GetActive()
        {
            return client.GetResult<List<CategoryItem>>("api/categories");
        }

        public Task<ApiResult<List<CategoryItem>>> GetAll()
        {
            return client.GetResult<List<CategoryItem>>("api/categories?includeInactive=true");
        }

        public Task<ApiResult<CategoryItem>> Create(CreateCategoryBody body)
        {
            return client.PostResult<CreateCategoryBody, CategoryItem>("api/categories", body);
        }

        public Task<ApiResult<CategoryItem>> Update(int id, UpdateCategoryBody body)
        {
            return client.PutResult<UpdateCategoryBody, CategoryItem>($"api/categories/{id}", body);
        }

        public Task<ApiResult<object>> Retire(int id)
        {
            return client.DeleteResult($"api/categories/{id}");
        }
    }
}
