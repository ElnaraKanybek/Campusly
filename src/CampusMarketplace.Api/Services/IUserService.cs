using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface IUserService
    {
        Task<List<UserProfile>> GetAll(string? email);
        Task<UserProfile?> GetById(Guid id);

        // The signed-in caller's profile, or null when they have not created one yet.
        Task<UserProfile?> GetCurrent();

        // The signed-in caller's profile; throws ForbiddenException when they have not created one yet.
        Task<UserProfile> RequireCurrent();

        Task<UserProfile> Create(CreateUserRequest request);
        Task<UserProfile?> Update(Guid id, UpdateUserRequest request);
        Task<bool> Delete(Guid id);
    }
}
