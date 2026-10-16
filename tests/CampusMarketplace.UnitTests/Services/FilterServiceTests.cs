using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using NSubstitute;

namespace CampusMarketplace.UnitTests.Services
{
    public class FilterServiceTests
    {
        private readonly IFilterRepository repository = Substitute.For<IFilterRepository>();
        private readonly ICategoryService categoryService = Substitute.For<ICategoryService>();
        private readonly FilterService service;

        public FilterServiceTests()
        {
            repository.GetActiveOptions(FilterOptionType.Condition).Returns(
            [
                new FilterOption { Type = FilterOptionType.Condition, Value = "New" },
                new FilterOption { Type = FilterOptionType.Condition, Value = "Good" }
            ]);
            repository.GetActiveOptions(FilterOptionType.Campus).Returns(
            [
                new FilterOption { Type = FilterOptionType.Campus, Value = "North" }
            ]);
            categoryService.GetById(1).Returns(new Category { Id = 1, IsActive = true });
            categoryService.GetById(2).Returns(new Category { Id = 2, IsActive = false });
            service = new FilterService(repository, categoryService);
        }

        [Fact]
        public async Task ValidateCriteria_ValidFilters_NormalizesCasing()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(10, 50, " good ", 1, "NORTH"));

            Assert.True(result.IsValid);
            Assert.Equal("Good", result.Condition);
            Assert.Equal("North", result.Campus);
            Assert.Equal(1, result.CategoryId);
        }

        [Fact]
        public async Task ValidateCriteria_NoFilters_IsValid()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, null, null, null));

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateCriteria_MinAboveMax_ReportsError()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(50, 10, null, null, null));

            Assert.Contains("MinPrice cannot be greater than MaxPrice.", result.Errors);
        }

        [Fact]
        public async Task ValidateCriteria_NegativePrices_ReportsBoth()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(-1, -2, null, null, null));

            Assert.Equal(2, result.Errors.Count);
            Assert.Null(result.MinPrice);
            Assert.Null(result.MaxPrice);
        }

        [Fact]
        public async Task ValidateCriteria_CollectsEveryError()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(50, 10, "Bogus", 2, "Mars"));

            Assert.False(result.IsValid);
            Assert.Equal(4, result.Errors.Count);
        }

        [Fact]
        public async Task ValidateCriteria_InactiveCategory_ReportsError()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, null, 2, null));

            Assert.Single(result.Errors);
            Assert.Null(result.CategoryId);
        }
    }
}
