using CampusMarketplace.Data.Context;
using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Data.Repositories
{
    public sealed class PasswordResetRepository(CampusMarketplaceDbContext context) : IPasswordResetRepository
    {
        public async Task<PasswordResetToken?> GetByTokenHash(string tokenHash)
        {
            return await context.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
        }

        public async Task Add(PasswordResetToken token)
        {
            context.PasswordResetTokens.Add(token);
            await context.SaveChangesAsync();
        }

        public async Task Update(PasswordResetToken token)
        {
            context.PasswordResetTokens.Update(token);
            await context.SaveChangesAsync();
        }
    }
}
