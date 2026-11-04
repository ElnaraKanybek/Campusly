using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using NSubstitute;

namespace CampusMarketplace.UnitTests.Services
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
    }
}
