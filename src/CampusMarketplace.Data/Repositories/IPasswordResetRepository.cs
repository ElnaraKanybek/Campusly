using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Data.Repositories
{
    public interface IPasswordResetRepository
    {
        Task<PasswordResetToken?> GetByTokenHash(string tokenHash);
        Task Add(PasswordResetToken token);
        Task Update(PasswordResetToken token);
    }
}
