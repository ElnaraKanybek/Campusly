using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Services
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
