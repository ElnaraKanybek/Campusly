using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using CampusMarketplace.Catalog.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Catalog.Api.Services
{
    public sealed class CategoryService(ICategoryRepository repository) : ICategoryService
    {
        public Task<List<Category>> GetAll(bool includeInactive)
        {
            return repository.GetAll(includeInactive);
        }

        public Task<Category?> GetById(int id)
        {
            return repository.GetById(id);
        }

        public async Task<Category> Create(CreateCategoryRequest request)
        {
            CategoryRules.Validate(request.Name, request.Description);

            var name = request.Name.Trim();
            var slug = CategoryRules.GenerateSlug(name);

            if (await repository.NameOrSlugExists(name, slug, null))
            {
                throw new ConflictException($"A category named '{name}' already exists.");
            }

            var category = new Category
            {
                Name = name,
                Slug = slug,
                Description = request.Description?.Trim() ?? string.Empty,
                IsActive = true
            };

            await SaveOrConflict(() => repository.Add(category), name);
            return category;
        }

        public async Task<Category?> Update(int id, UpdateCategoryRequest request)
        {
            CategoryRules.Validate(request.Name, request.Description);

            var category = await repository.GetById(id);
            if (category is null)
            {
                return null;
            }

            var name = request.Name.Trim();
            var slug = CategoryRules.GenerateSlug(name);

            if (await repository.NameOrSlugExists(name, slug, id))
            {
                throw new ConflictException($"A category named '{name}' already exists.");
            }

            category.Name = name;
            category.Slug = slug;
            category.Description = request.Description?.Trim() ?? string.Empty;
            category.IsActive = request.IsActive;

            await SaveOrConflict(() => repository.Update(category), name);
            return category;
        }

        public async Task<bool> Delete(int id)
        {
            var category = await repository.GetById(id);
            if (category is null)
            {
                return false;
            }

            // Soft delete: listings in other services may still reference this id.
            category.IsActive = false;
            await repository.Update(category);
            return true;
        }

        // Two requests can pass the duplicate check together; the unique index then rejects the loser.
        private static async Task SaveOrConflict(Func<Task> save, string name)
        {
            try
            {
                await save();
            }
            catch (DbUpdateException)
            {
                throw new ConflictException($"A category named '{name}' already exists.");
            }
        }
    }
}
