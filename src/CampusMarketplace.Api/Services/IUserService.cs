using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Services
{
    public interface IUserService
    {
        Task<List<UserProfile>> GetAll(string? email);
        Task<UserProfile?> GetById(Guid id);
        Task<UserProfile> Create(CreateUserRequest request);
        Task<UserProfile?> Update(Guid id, UpdateUserRequest request);
        Task<bool> Delete(Guid id);
    }
}
