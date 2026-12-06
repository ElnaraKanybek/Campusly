using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Domain.Entities;

namespace CampusMarketplace.Catalog.Api.Services
{
    public interface IUserService
    {
        Task<List<UserProfile>> GetAll(string? email);
        Task<UserProfile?> GetById(Guid id);
        Task<UserProfile?> GetCurrent();
        Task<UserProfile> RequireCurrent();
        Task<UserProfile> Create(CreateUserRequest request);
        Task<UserProfile?> Update(Guid id, UpdateUserRequest request);
        Task<bool> Delete(Guid id);
        Task<UserProfile> SetProfilePicture(IFormFile file);
        Task<ProfilePictureContent?> OpenProfilePicture();
        Task<bool> RemoveProfilePicture();
    }
}
