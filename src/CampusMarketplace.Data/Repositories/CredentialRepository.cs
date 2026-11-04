using CampusMarketplace.Data.Context;
using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Data.Repositories
{
    public sealed class CredentialRepository(CampusMarketplaceDbContext context) : ICredentialRepository
    {
        public async Task<UserCredential?> GetByEmail(string email)
        {
            return await context.Credentials.FirstOrDefaultAsync(c => c.Email == email);
        }

        public async Task<UserCredential?> GetByUserId(Guid userId)
        {
            return await context.Credentials.FirstOrDefaultAsync(c => c.UserId == userId);
        }

        public async Task Add(UserCredential credential)
        {
            context.Credentials.Add(credential);
            await context.SaveChangesAsync();
        }

        public async Task Update(UserCredential credential)
        {
            context.Credentials.Update(credential);
            await context.SaveChangesAsync();
        }
    }
}
