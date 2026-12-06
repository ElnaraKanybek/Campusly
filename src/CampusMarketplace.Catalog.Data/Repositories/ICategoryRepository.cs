using CampusMarketplace.Catalog.Domain.Entities;

namespace CampusMarketplace.Catalog.Data.Repositories
{
    public interface ICategoryRepository
    {
        Task<List<Category>> GetAll(bool includeInactive);
        Task<Category?> GetById(int id);
        Task<Category?> GetByName(string name);
        Task<bool> NameOrSlugExists(string name, string slug, int? excludeId);
        Task Add(Category category);
        Task Update(Category category);
    }
}
