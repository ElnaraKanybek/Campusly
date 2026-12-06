using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Listings.Api.Clients;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Api.Services;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using NSubstitute;

namespace CampusMarketplace.Listings.UnitTests.Services
{
    public class SearchServiceTests
    {
        private readonly ISearchRepository repository = Substitute.For<ISearchRepository>();
        private readonly ICatalogClient catalogClient = Substitute.For<ICatalogClient>();
        private readonly SearchService service;

        public SearchServiceTests()
        {
            repository.Search(Arg.Any<SearchQuery>()).Returns(new PagedResult<Listing>());
            service = new SearchService(repository, catalogClient);
        }

        [Fact]
        public async Task Search_NoFilters_SplitsTermsAndSkipsFilterValidation()
        {
            await service.Search(Request(q: "  calculus   textbook "));

            await catalogClient.DidNotReceive().ValidateFilters(Arg.Any<FilterValidationRequestDto>(), Arg.Any<CancellationToken>());
            await repository.Received(1).Search(Arg.Is<SearchQuery>(query =>
                query.Terms.SequenceEqual(new[] { "calculus", "textbook" })
                && query.Sort == "newest" && query.Page == 1 && query.PageSize == 20
                && query.MinPrice == null && query.Condition == null && query.CategoryId == null && query.Campus == null));
        }

        [Fact]
        public async Task Search_FilterErrors_ThrowsWithEveryErrorAndDoesNotQuery()
        {
            catalogClient.ValidateFilters(Arg.Any<FilterValidationRequestDto>(), Arg.Any<CancellationToken>()).Returns(new FilterValidationResultDto(
                false,
                ["MinPrice cannot be greater than MaxPrice.", "Campus 'moon' is not valid. Allowed: Downtown, North, South."],
                null));

            var exception = await Assert.ThrowsAsync<FilterValidationFailedException>(() => service.Search(Request(minPrice: 50, maxPrice: 10, campus: "moon")));

            Assert.Equal(["MinPrice cannot be greater than MaxPrice.", "Campus 'moon' is not valid. Allowed: Downtown, North, South."], exception.Errors);
            await repository.DidNotReceive().Search(Arg.Any<SearchQuery>());
        }

        [Fact]
        public async Task Search_ValidFilters_PassesNormalisedValuesToRepository()
        {
            catalogClient.ValidateFilters(Arg.Any<FilterValidationRequestDto>(), Arg.Any<CancellationToken>()).Returns(new FilterValidationResultDto(
                true,
                [],
                new FilterValidationRequestDto(10, 100, "LikeNew", 3, "North")));

            await service.Search(Request(minPrice: 10, maxPrice: 100, condition: "likenew", categoryId: 3, campus: "NORTH"));

            await catalogClient.Received(1).ValidateFilters(Arg.Is<FilterValidationRequestDto>(c => c.Condition == "likenew" && c.Campus == "NORTH"), Arg.Any<CancellationToken>());
            await repository.Received(1).Search(Arg.Is<SearchQuery>(query =>
                query.MinPrice == 10 && query.MaxPrice == 100 && query.Condition == ItemCondition.LikeNew
                && query.CategoryId == 3 && query.Campus == "North"));
        }

        [Fact]
        public async Task Search_SortAnyCasing_UsesCanonicalSort()
        {
            await service.Search(Request(sort: " PRICE_DESC "));

            await repository.Received(1).Search(Arg.Is<SearchQuery>(query => query.Sort == "price_desc"));
        }

        [Fact]
        public async Task Search_EmptySort_DefaultsToNewest()
        {
            await service.Search(Request(sort: ""));

            await repository.Received(1).Search(Arg.Is<SearchQuery>(query => query.Sort == "newest"));
        }

        [Fact]
        public async Task Search_UnknownSort_ThrowsBeforeQuerying()
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Search(Request(sort: "cheapest")));

            Assert.Contains("Allowed: newest, price_asc, price_desc.", exception.Message);
            await repository.DidNotReceive().Search(Arg.Any<SearchQuery>());
        }

        [Fact]
        public async Task Search_TooManyKeywords_ThrowsBeforeQuerying()
        {
            var query = string.Join(' ', Enumerable.Range(1, 11).Select(i => $"t{i}"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Search(Request(q: query)));

            Assert.Equal("A search can have at most 10 keywords.", exception.Message);
            await repository.DidNotReceive().Search(Arg.Any<SearchQuery>());
        }

        [Theory]
        [InlineData(0, 20)]
        [InlineData(1, 0)]
        [InlineData(1, 51)]
        public async Task Search_PagingOutOfRange_ThrowsBeforeQuerying(int page, int pageSize)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Search(Request(page: page, pageSize: pageSize)));

            await repository.DidNotReceive().Search(Arg.Any<SearchQuery>());
        }

        [Fact]
        public async Task Search_ReturnsTheRepositoryPage()
        {
            var expected = new PagedResult<Listing> { Items = [new Listing { Title = "Desk lamp" }], Page = 2, PageSize = 10, TotalCount = 11, TotalPages = 2 };
            repository.Search(Arg.Any<SearchQuery>()).Returns(expected);

            var result = await service.Search(Request(page: 2, pageSize: 10));

            Assert.Same(expected, result);
        }

        private static SearchListingsRequest Request(
            string? q = null, decimal? minPrice = null, decimal? maxPrice = null, string? condition = null,
            int? categoryId = null, string? campus = null, string sort = "newest", int page = 1, int pageSize = 20)
        {
            return new SearchListingsRequest(q, minPrice, maxPrice, condition, categoryId, campus, sort, page, pageSize);
        }
    }
}
