using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Domain.Entities;

namespace CampusMarketplace.Catalog.Api.Services
{
    public interface ICategoryService
    {
        Task<List<Category>> GetAll(bool includeInactive);
        Task<Category?> GetById(int id);
        Task<Category> Create(CreateCategoryRequest request);
        Task<Category?> Update(int id, UpdateCategoryRequest request);
        Task<bool> Delete(int id);
    }
}
