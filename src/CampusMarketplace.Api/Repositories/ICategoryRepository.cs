using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface ICategoryRepository
    {
        Task<List<Category>> GetAll(bool includeInactive);
        Task<Category?> GetById(int id);
        Task<bool> NameOrSlugExists(string name, string slug, int? excludeId);
        Task Add(Category category);
        Task Update(Category category);
    }
}
