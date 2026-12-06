using CampusMarketplace.Catalog.Data.Context;
using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Catalog.Data.Repositories
{
    public sealed class UserRepository(CatalogDbContext context) : IUserRepository
    {
        public async Task<List<UserProfile>> GetAllActive()
        {
            return await context.Users.AsNoTracking()
                .Where(u => u.IsActive)
                .OrderBy(u => u.LastName)
                .ThenBy(u => u.FirstName)
                .ToListAsync();
        }

        public async Task<UserProfile?> GetById(Guid id)
        {
            return await context.Users.FirstOrDefaultAsync(u => u.Id == id);
        }

        public async Task<UserProfile?> GetByEmail(string email)
        {
            return await context.Users.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<UserProfile?> GetBySubject(string subject)
        {
            if (string.IsNullOrWhiteSpace(subject))
            {
                return null;
            }

            return await context.Users.FirstOrDefaultAsync(u => u.IdentitySubject == subject && u.IsActive);
        }

        public async Task Add(UserProfile user)
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        }

        public async Task Update(UserProfile user)
        {
            context.Users.Update(user);
            await context.SaveChangesAsync();
        }
    }
}
