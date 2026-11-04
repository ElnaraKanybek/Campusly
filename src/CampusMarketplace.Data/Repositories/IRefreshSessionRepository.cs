using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Data.Repositories
{
    public interface IRefreshSessionRepository
    {
        Task<RefreshSession?> GetByTokenHash(string tokenHash);
        Task Add(RefreshSession session);
        Task Update(RefreshSession session);
        Task RevokeAllForUser(Guid userId, DateTime revokedAt);
    }
}
