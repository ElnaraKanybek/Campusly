using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Api
{
    public interface IUsersApi
    {
        Task<ApiResult<UserItem>> GetMe();
        Task<ApiResult<UserItem>> Create(CreateUserBody body);
        Task<ApiResult<UserItem>> Update(Guid id, UpdateUserBody body);
        Task<ApiResult<UserSummary>> GetSummary(Guid id);
        Task<ApiResult<UserItem>> UploadPicture(string fileName, string contentType, Stream content);
    }

    public sealed class UsersApi(ApiClient client) : IUsersApi
    {
        public Task<ApiResult<UserItem>> GetMe()
        {
            return client.GetResult<UserItem>("api/users/me");
        }

        public Task<ApiResult<UserItem>> Create(CreateUserBody body)
        {
            return client.PostResult<CreateUserBody, UserItem>("api/users", body);
        }

        public Task<ApiResult<UserItem>> Update(Guid id, UpdateUserBody body)
        {
            return client.PutResult<UpdateUserBody, UserItem>($"api/users/{id}", body);
        }

        public Task<ApiResult<UserItem>> UploadPicture(string fileName, string contentType, Stream content)
        {
            return client.PutFileResult<UserItem>("api/users/me/picture", fileName, contentType, content);
        }

        public Task<ApiResult<UserSummary>> GetSummary(Guid id)
        {
            return client.GetResult<UserSummary>($"api/users/{id}/summary");
        }
    }
}
