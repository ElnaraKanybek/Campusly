using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Data.Repositories
{
    public interface IUserRepository
    {
        Task<List<UserProfile>> GetAllActive();
        Task<UserProfile?> GetById(Guid id);
        Task<UserProfile?> GetByEmail(string email);
        Task<UserProfile?> GetBySubject(string subject);
        Task Add(UserProfile user);
        Task Update(UserProfile user);
    }
}
