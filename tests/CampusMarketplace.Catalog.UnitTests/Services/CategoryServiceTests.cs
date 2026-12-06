using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Services
{
    public class CategoryServiceTests
    {
        private readonly ICategoryRepository repository = Substitute.For<ICategoryRepository>();
        private readonly CategoryService service;

        public CategoryServiceTests()
        {
            service = new CategoryService(repository);
        }

        [Theory]
        [InlineData("Textbooks", "textbooks")]
        [InlineData("  Dorm   Furniture ", "dorm-furniture")]
        [InlineData("Calculators & Tech!", "calculators-tech")]
        [InlineData("Sci-Fi -- Books", "sci-fi-books")]
        public async Task Create_GeneratesSlug(string name, string expectedSlug)
        {
            var category = await service.Create(new CreateCategoryRequest(name, "desc"));

            Assert.Equal(expectedSlug, category.Slug);
            Assert.Equal(name.Trim(), category.Name);
            Assert.True(category.IsActive);
        }

        [Fact]
        public async Task Create_DuplicateName_ThrowsConflict()
        {
            repository.NameOrSlugExists("Textbooks", "textbooks", null).Returns(true);

            await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateCategoryRequest("Textbooks", "")));
            await repository.DidNotReceive().Add(Arg.Any<Category>());
        }

        [Theory]
        [InlineData("")]
        [InlineData("a")]
        [InlineData("!!!")]
        public async Task Create_InvalidName_Throws(string name)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(new CreateCategoryRequest(name, "")));
        }

        [Fact]
        public async Task Update_ToOtherCategoryName_ThrowsConflict()
        {
            repository.GetById(1).Returns(new Category { Id = 1, Name = "Textbooks", Slug = "textbooks" });
            repository.NameOrSlugExists("Furniture", "furniture", 1).Returns(true);

            await Assert.ThrowsAsync<ConflictException>(() => service.Update(1, new UpdateCategoryRequest("Furniture", "", true)));
        }

        [Fact]
        public async Task Delete_SoftDeletes()
        {
            var category = new Category { Id = 1, Name = "Textbooks", IsActive = true };
            repository.GetById(1).Returns(category);

            Assert.True(await service.Delete(1));
            Assert.False(category.IsActive);
            await repository.Received(1).Update(category);
        }

        [Fact]
        public async Task Delete_Missing_ReturnsFalse()
        {
            Assert.False(await service.Delete(99));
        }

        [Fact]
        public async Task Create_RaceLostToUniqueIndex_ThrowsConflict()
        {
            repository.Add(Arg.Any<Category>()).Returns(Task.FromException(new DbUpdateException()));

            var exception = await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateCategoryRequest("Textbooks", "")));

            Assert.Equal("A category named 'Textbooks' already exists.", exception.Message);
        }

        [Fact]
        public async Task Update_RaceLostToUniqueIndex_ThrowsConflict()
        {
            repository.GetById(1).Returns(new Category { Id = 1, Name = "Textbooks", Slug = "textbooks" });
            repository.Update(Arg.Any<Category>()).Returns(Task.FromException(new DbUpdateException()));

            await Assert.ThrowsAsync<ConflictException>(() => service.Update(1, new UpdateCategoryRequest("Furniture", "", true)));
        }

        [Fact]
        public async Task Update_NewName_RegeneratesSlugAndPersists()
        {
            var category = new Category { Id = 1, Name = "Textbooks", Slug = "textbooks", IsActive = true };
            repository.GetById(1).Returns(category);

            var updated = await service.Update(1, new UpdateCategoryRequest(" Lab Kits ", " Goggles ", false));

            Assert.Equal("Lab Kits", updated!.Name);
            Assert.Equal("lab-kits", updated.Slug);
            Assert.Equal("Goggles", updated.Description);
            Assert.False(updated.IsActive);
            await repository.Received(1).Update(category);
        }

        [Fact]
        public async Task Update_UnknownId_ReturnsNull()
        {
            Assert.Null(await service.Update(99, new UpdateCategoryRequest("Lab Kits", "", true)));
            await repository.DidNotReceive().Update(Arg.Any<Category>());
        }

        [Fact]
        public async Task Update_InvalidName_ThrowsBeforeTouchingTheRepository()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Update(1, new UpdateCategoryRequest("!!!", "", true)));
            await repository.DidNotReceive().GetById(Arg.Any<int>());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetAll_PassesIncludeInactiveToRepository(bool includeInactive)
        {
            await service.GetAll(includeInactive);

            await repository.Received(1).GetAll(includeInactive);
        }

        [Fact]
        public async Task GetById_UnknownId_ReturnsNull()
        {
            Assert.Null(await service.GetById(99));
        }

        [Fact]
        public async Task Update_SameNameSameCategory_Succeeds()
        {
            var category = new Category { Id = 1, Name = "Textbooks", Slug = "textbooks", IsActive = true };
            repository.GetById(1).Returns(category);
            repository.NameOrSlugExists("Textbooks", "textbooks", 1).Returns(false);

            var updated = await service.Update(1, new UpdateCategoryRequest("Textbooks", "New description", true));

            Assert.Equal("New description", updated!.Description);
            await repository.Received(1).Update(category);
        }

        [Fact]
        public async Task Update_DifferentCaseOfOtherCategorysName_ThrowsConflict()
        {
            repository.GetById(2).Returns(new Category { Id = 2, Name = "Electronics", Slug = "electronics" });
            repository.NameOrSlugExists("BOOKS", "books", 2).Returns(true);

            await Assert.ThrowsAsync<ConflictException>(() => service.Update(2, new UpdateCategoryRequest("BOOKS", "", true)));
            await repository.DidNotReceive().Update(Arg.Any<Category>());
        }
    }
}
