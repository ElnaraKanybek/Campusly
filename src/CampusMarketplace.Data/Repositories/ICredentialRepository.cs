using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Data.Repositories
{
    public interface ICredentialRepository
    {
        Task<UserCredential?> GetByEmail(string email);
        Task<UserCredential?> GetByUserId(Guid userId);
        Task Add(UserCredential credential);
        Task Update(UserCredential credential);
    }
}
