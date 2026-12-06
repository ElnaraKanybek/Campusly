using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Enums;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Services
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
        public async Task ValidateCriteria_NegativeMinAndUnknownValues_ReportsEveryErrorInOrder()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(-1, 10, "mint", 2, "moon"));

            Assert.Equal(
            [
                "MinPrice cannot be negative.",
                "Condition 'mint' is not valid. Allowed: New, Good.",
                "Campus 'moon' is not valid. Allowed: North.",
                "Category 2 does not exist or is inactive."
            ], result.Errors);
            Assert.Equal(10, result.MaxPrice);
        }

        [Fact]
        public async Task ValidateCriteria_InactiveCategory_ReportsError()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, null, 2, null));

            Assert.Single(result.Errors);
            Assert.Null(result.CategoryId);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(25, 25)]
        public async Task ValidateCriteria_MinEqualsMaxOrZero_IsValid(int min, int max)
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(min, max, null, null, null));

            Assert.True(result.IsValid);
            Assert.Equal(min, result.MinPrice);
            Assert.Equal(max, result.MaxPrice);
        }

        [Fact]
        public async Task ValidateCriteria_WhitespaceValues_TreatedAsNotSet()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, "   ", null, "\t"));

            Assert.True(result.IsValid);
            Assert.Null(result.Condition);
            Assert.Null(result.Campus);
            await repository.DidNotReceive().GetActiveOptions(Arg.Any<FilterOptionType>());
        }

        [Fact]
        public async Task ValidateCriteria_UnknownCondition_ListsAllowedValues()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, " mint ", null, null));

            Assert.Equal(["Condition 'mint' is not valid. Allowed: New, Good."], result.Errors);
        }

        [Fact]
        public async Task ValidateCriteria_UnknownCategory_ReportsError()
        {
            var result = await service.ValidateCriteria(new FilterCriteriaRequest(null, null, null, 99, null));

            Assert.Equal(["Category 99 does not exist or is inactive."], result.Errors);
        }

        [Fact]
        public async Task GetOptions_ReturnsVocabularyAndActiveCategoriesFromCategoryService()
        {
            repository.GetPriceRanges().Returns([new PriceRangePreset { Label = "Under $25", MaxPrice = 25m }]);
            categoryService.GetAll(false).Returns([new Category { Id = 1, IsActive = true }]);

            var options = await service.GetOptions();

            Assert.Equal(["New", "Good"], options.Conditions.Select(o => o.Value));
            Assert.Equal(["North"], options.Campuses.Select(o => o.Value));
            Assert.Single(options.PriceRanges);
            Assert.Single(options.Categories);
            await categoryService.Received(1).GetAll(includeInactive: false);
        }
    }
}
