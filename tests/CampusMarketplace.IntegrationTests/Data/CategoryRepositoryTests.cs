using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    [Collection(ApiCollection.Name)]
    public sealed class CategoryRepositoryTests(CampusApiFactory factory) : IAsyncLifetime
    {
        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task GetAll_FreshDatabase_ReturnsTheSixSeededCategories()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            var all = await categories.GetAll(includeInactive: true);

            Assert.Equal(["Books", "Clothing", "Electronics", "Furniture", "Other", "School Supplies"], all.Select(c => c.Name).ToArray());
            Assert.Equal([1, 2, 3, 4, 5, 6], all.Select(c => c.Id).Order().ToArray());
        }

        [Fact]
        public async Task GetByName_DifferentCase_ReturnsTheCategory()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            var found = await categories.GetByName(" school supplies ");

            Assert.Equal(5, found!.Id);
        }

        [Fact]
        public async Task GetByName_UnknownName_ReturnsNull()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            Assert.Null(await categories.GetByName("Nope"));
        }

        [Fact]
        public async Task GetAll_ExcludingInactive_SkipsDeactivatedCategories()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();
            var added = new Category { Name = "Retired", Slug = "retired", Description = "", IsActive = false };
            await categories.Add(added);

            var active = await categories.GetAll(includeInactive: false);
            var all = await categories.GetAll(includeInactive: true);

            Assert.DoesNotContain(active, c => c.Name == "Retired");
            Assert.Contains(all, c => c.Name == "Retired");
        }

        [Fact]
        public async Task Add_DuplicateName_ThrowsDbUpdateException()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                categories.Add(new Category { Name = "Books", Slug = "books-two", Description = "" }));
        }

        [Fact]
        public async Task Add_DuplicateSlug_ThrowsDbUpdateException()
        {
            using var scope = factory.Services.CreateScope();
            var categories = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                categories.Add(new Category { Name = "Books Two", Slug = "books", Description = "" }));
        }
    }
}
