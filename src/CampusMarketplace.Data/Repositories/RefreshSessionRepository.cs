using CampusMarketplace.Data.Context;
using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Data.Repositories
{
    public sealed class RefreshSessionRepository(CampusMarketplaceDbContext context) : IRefreshSessionRepository
    {
        public async Task<RefreshSession?> GetByTokenHash(string tokenHash)
        {
            return await context.RefreshSessions.FirstOrDefaultAsync(s => s.TokenHash == tokenHash);
        }

        public async Task Add(RefreshSession session)
        {
            context.RefreshSessions.Add(session);
            await context.SaveChangesAsync();
        }

        public async Task Update(RefreshSession session)
        {
            context.RefreshSessions.Update(session);
            await context.SaveChangesAsync();
        }

        public async Task RevokeAllForUser(Guid userId, DateTime revokedAt)
        {
            await context.RefreshSessions
                .Where(s => s.UserId == userId && s.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, revokedAt));
        }
    }
}
