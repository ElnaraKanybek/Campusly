using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IUserRepository
    {
        Task<List<UserProfile>> GetAllActive();
        Task<UserProfile?> GetById(Guid id);
        Task<UserProfile?> GetByEmail(string email);
        Task Add(UserProfile user);
        Task Update(UserProfile user);
    }
}
