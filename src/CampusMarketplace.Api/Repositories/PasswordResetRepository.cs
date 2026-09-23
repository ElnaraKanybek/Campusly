using CampusMarketplace.Api.Data;
using CampusMarketplace.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Api.Repositories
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
