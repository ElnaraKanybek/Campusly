using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IPasswordResetRepository
    {
        Task<PasswordResetToken?> GetByTokenHash(string tokenHash);
        Task Add(PasswordResetToken token);
        Task Update(PasswordResetToken token);
    }
}
