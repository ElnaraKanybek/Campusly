using System.Text;
using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;

namespace CampusMarketplace.Api.Services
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
            Validate(request.Name, request.Description);

            var name = request.Name.Trim();
            var slug = GenerateSlug(name);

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

            await repository.Add(category);
            return category;
        }

        public async Task<Category?> Update(int id, UpdateCategoryRequest request)
        {
            Validate(request.Name, request.Description);

            var category = await repository.GetById(id);
            if (category is null)
            {
                return null;
            }

            var name = request.Name.Trim();
            var slug = GenerateSlug(name);

            if (await repository.NameOrSlugExists(name, slug, id))
            {
                throw new ConflictException($"A category named '{name}' already exists.");
            }

            category.Name = name;
            category.Slug = slug;
            category.Description = request.Description?.Trim() ?? string.Empty;
            category.IsActive = request.IsActive;

            await repository.Update(category);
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

        private static void Validate(string name, string? description)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Name is required.");
            }

            var trimmed = name.Trim();
            if (trimmed.Length < 2 || trimmed.Length > 50)
            {
                throw new InvalidOperationException("Name must be between 2 and 50 characters.");
            }

            if (description is not null && description.Trim().Length > 250)
            {
                throw new InvalidOperationException("Description cannot exceed 250 characters.");
            }

            if (GenerateSlug(trimmed).Length == 0)
            {
                throw new InvalidOperationException("Name must contain at least one letter or digit.");
            }
        }

        private static string GenerateSlug(string name)
        {
            var builder = new StringBuilder();
            foreach (var character in name.Trim().ToLowerInvariant())
            {
                if (char.IsWhiteSpace(character) || character == '-')
                {
                    builder.Append('-');
                }
                else if (char.IsAsciiLetterOrDigit(character))
                {
                    builder.Append(character);
                }
            }

            var slug = builder.ToString();
            while (slug.Contains("--"))
            {
                slug = slug.Replace("--", "-");
            }

            return slug.Trim('-');
        }
    }
}
