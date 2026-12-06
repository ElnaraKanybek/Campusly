using CampusMarketplace.Catalog.Data.Context;
using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Catalog.Data.Repositories
{
    public sealed class CategoryRepository(CatalogDbContext context) : ICategoryRepository
    {
        public async Task<List<Category>> GetAll(bool includeInactive)
        {
            var query = context.Categories.AsNoTracking();

            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            return await query.OrderBy(c => c.Name).ToListAsync();
        }

        public async Task<Category?> GetById(int id)
        {
            return await context.Categories.FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<Category?> GetByName(string name)
        {
            var lowerName = name.Trim().ToLower();
            return await context.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == lowerName);
        }

        public async Task<bool> NameOrSlugExists(string name, string slug, int? excludeId)
        {
            var lowerName = name.ToLower();
            return await context.Categories.AnyAsync(c =>
                (c.Name.ToLower() == lowerName || c.Slug == slug) && (excludeId == null || c.Id != excludeId));
        }

        public async Task Add(Category category)
        {
            context.Categories.Add(category);
            await context.SaveChangesAsync();
        }

        public async Task Update(Category category)
        {
            context.Categories.Update(category);
            await context.SaveChangesAsync();
        }
    }
}
