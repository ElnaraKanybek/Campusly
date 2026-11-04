using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Search
{
    // Listings are created through the real endpoints, so the tests also cover the soft-delete filter and
    // the Listings read that Search is allowed to make.
    [Collection(ApiCollection.Name)]
    public sealed class SearchEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private HttpClient seller = null!;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), Scopes.UsersWrite, Scopes.ListingsWrite));
            var profile = await seller.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, profile.StatusCode);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Search_KeywordAndFilters_ReturnsOnlyMatchingListings()
        {
            await Post("TI-84 calculator", price: 40m, condition: "Good", campus: "Downtown");
            await Post("TI-84 calculator", price: 20m, condition: "Fair", campus: "Downtown");
            await Post("TI-84 calculator", price: 30m, condition: "Good", campus: "North");
            await Post("Calculus textbook", price: 60m, condition: "Good", campus: "Downtown");

            var body = await Search("q=calculator&condition=good&campus=downtown");

            var item = Assert.Single(Items(body));
            Assert.Equal(40m, item.GetProperty("price").GetDecimal());
            Assert.Equal("Good", item.GetProperty("condition").GetString());
            Assert.Equal("Downtown", item.GetProperty("campus").GetString());
        }

        [Fact]
        public async Task Search_PriceRangeAndCategory_AppliesEveryFilter()
        {
            await Post("Desk lamp", price: 10m, categoryId: 2);
            await Post("Desk lamp", price: 30m, categoryId: 2);
            await Post("Desk lamp", price: 30m, categoryId: 3);
            await Post("Desk lamp", price: 90m, categoryId: 2);

            var body = await Search("q=lamp&minPrice=20&maxPrice=50&categoryId=2");

            var item = Assert.Single(Items(body));
            Assert.Equal(30m, item.GetProperty("price").GetDecimal());
            Assert.Equal(2, item.GetProperty("categoryId").GetInt32());
        }

        [Fact]
        public async Task Search_MultipleTerms_RequiresEveryTermInTitleOrDescription()
        {
            await Post("Calculus textbook", description: "9th edition");
            await Post("Calculus workbook", description: "Practice problems");
            await Post("Desk lamp", description: "Perfect for reading a calculus textbook at night");

            var body = await Search("q=calculus%20textbook");

            Assert.Equal(["Calculus textbook", "Desk lamp"], Items(body).Select(i => i.GetProperty("title").GetString()!).Order());
        }

        [Fact]
        public async Task Search_AnyCasing_Matches()
        {
            await Post("Calculus Textbook");

            var body = await Search("q=cALCULUS");

            Assert.Single(Items(body));
        }

        [Fact]
        public async Task Search_SoftDeletedListing_NeverAppears()
        {
            var id = await Post("Calculus textbook");
            Assert.Single(Items(await Search("q=calculus")));

            var delete = await seller.DeleteAsync($"/api/listings/{id}");
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

            var body = await Search("q=calculus");
            Assert.Empty(Items(body));
            Assert.Equal(0, body.GetProperty("totalCount").GetInt32());
            Assert.Equal(0, body.GetProperty("totalPages").GetInt32());
        }

        [Fact]
        public async Task Search_Paging_ReturnsPageSliceAndTotals()
        {
            for (var i = 1; i <= 3; i++)
            {
                await Post($"Desk lamp {i}");
            }

            var first = await Search("q=lamp&pageSize=2&page=1");
            var second = await Search("q=lamp&pageSize=2&page=2");

            Assert.Equal(2, Items(first).Count());
            Assert.Single(Items(second));
            foreach (var body in new[] { first, second })
            {
                Assert.Equal(3, body.GetProperty("totalCount").GetInt32());
                Assert.Equal(2, body.GetProperty("totalPages").GetInt32());
                Assert.Equal(2, body.GetProperty("pageSize").GetInt32());
            }

            Assert.Equal(1, first.GetProperty("page").GetInt32());
            Assert.Equal(2, second.GetProperty("page").GetInt32());
        }

        [Fact]
        public async Task Search_Sort_OrdersByPriceOrNewest()
        {
            await Post("Desk lamp A", price: 30m);
            await Post("Desk lamp B", price: 10m);
            await Post("Desk lamp C", price: 20m);

            Assert.Equal([10m, 20m, 30m], Prices(await Search("q=lamp&sort=price_asc")));
            Assert.Equal([30m, 20m, 10m], Prices(await Search("q=lamp&sort=price_desc")));
            Assert.Equal(["Desk lamp C", "Desk lamp B", "Desk lamp A"], Items(await Search("q=lamp")).Select(i => i.GetProperty("title").GetString()!));
        }

        [Fact]
        public async Task Search_LongDescription_ReturnsSnippetOfAtMost150Characters()
        {
            await Post("Calculus textbook", description: new string('x', 300));

            var item = Assert.Single(Items(await Search("q=calculus")));

            Assert.Equal(150, item.GetProperty("snippet").GetString()!.Length);
        }

        [Theory]
        [InlineData("100%", "100% cotton hoodie")]
        [InlineData("%", "100% cotton hoodie")]
        public async Task Search_PercentSign_MatchesLiterallyNotAsWildcard(string term, string expectedTitle)
        {
            await Post("Calculus textbook");
            await Post("100% cotton hoodie");

            var body = await Search($"q={Uri.EscapeDataString(term)}");

            var item = Assert.Single(Items(body));
            Assert.Equal(expectedTitle, item.GetProperty("title").GetString());
        }

        [Fact]
        public async Task Search_UnderscoreAndBracket_MatchLiterallyNotAsWildcard()
        {
            await Post("Calculus textbook");

            Assert.Empty(Items(await Search("q=c_lculus")));
            Assert.Empty(Items(await Search($"q={Uri.EscapeDataString("[c]alculus")}")));
        }

        [Fact]
        public async Task Search_NoKeyword_ReturnsEveryListing()
        {
            await Post("Calculus textbook");
            await Post("Desk lamp");

            var body = await Search("");

            Assert.Equal(2, body.GetProperty("totalCount").GetInt32());
        }

        [Fact]
        public async Task Search_NoToken_Returns200()
        {
            var response = await factory.CreateAnonymousClient().GetAsync("/api/search?q=anything");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Search_ExpiredToken_StillReturns200()
        {
            var response = await factory.CreateClient(TestTokenIssuer.Expired(Guid.NewGuid())).GetAsync("/api/search?q=anything");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [InlineData("sort=cheapest", "Sort 'cheapest' is not valid. Allowed: newest, price_asc, price_desc.")]
        [InlineData("page=0", "Page must be 1 or greater.")]
        [InlineData("pageSize=0", "PageSize must be between 1 and 50.")]
        [InlineData("pageSize=51", "PageSize must be between 1 and 50.")]
        public async Task Search_InvalidSortOrPaging_Returns400WithError(string query, string expectedError)
        {
            var response = await factory.CreateAnonymousClient().GetAsync($"/api/search?{query}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(expectedError, body.GetProperty("error").GetString());
        }

        [Fact]
        public async Task Search_TenKeywords_Returns200()
        {
            var response = await factory.CreateAnonymousClient().GetAsync($"/api/search?q={Keywords(10)}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [InlineData(11)]
        [InlineData(600)]
        public async Task Search_TooManyKeywords_Returns400InsteadOfCrashing(int count)
        {
            var response = await factory.CreateAnonymousClient().GetAsync($"/api/search?q={Keywords(count)}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("A search can have at most 10 keywords.", body.GetProperty("error").GetString());
        }

        [Theory]
        [InlineData(int.MaxValue, 50)]
        [InlineData(99999999, 50)]
        public async Task Search_PageBeyondTheEnd_ReturnsEmptyPageNotAnError(int page, int pageSize)
        {
            await Post("Calculus textbook");

            var body = await Search($"q=calculus&page={page}&pageSize={pageSize}");

            Assert.Empty(Items(body));
            Assert.Equal(page, body.GetProperty("page").GetInt32());
            Assert.Equal(1, body.GetProperty("totalCount").GetInt32());
        }

        [Fact]
        public async Task Search_InvalidFilters_Returns400ListingEveryError()
        {
            var response = await factory.CreateAnonymousClient().GetAsync("/api/search?minPrice=100&maxPrice=10&condition=mint&campus=moon&categoryId=999");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var errors = body.GetProperty("errors").EnumerateArray().Select(e => e.GetString()!).ToList();
            Assert.Equal(4, errors.Count);
            Assert.Contains("MinPrice cannot be greater than MaxPrice.", errors);
            Assert.Contains(errors, e => e.StartsWith("Condition 'mint' is not valid."));
            Assert.Contains(errors, e => e.StartsWith("Campus 'moon' is not valid."));
            Assert.Contains("Category 999 does not exist or is inactive.", errors);
        }

        private async Task<Guid> Post(string title, string description = "Works perfectly.", decimal price = 25m, string condition = "Good", int categoryId = 1, string campus = "Downtown")
        {
            var response = await seller.PostAsJsonAsync("/api/listings", new { title, description, price, condition, categoryId, campus });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        private async Task<JsonElement> Search(string query)
        {
            var response = await factory.CreateAnonymousClient().GetAsync($"/api/search?{query}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        private static string Keywords(int count)
        {
            return string.Join('+', Enumerable.Range(1, count).Select(i => $"t{i}"));
        }

        private static IEnumerable<JsonElement> Items(JsonElement body)
        {
            return body.GetProperty("items").EnumerateArray();
        }

        private static List<decimal> Prices(JsonElement body)
        {
            return Items(body).Select(i => i.GetProperty("price").GetDecimal()).ToList();
        }
    }
}
