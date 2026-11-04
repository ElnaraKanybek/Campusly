using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Filters
{
    [Collection(ApiCollection.Name)]
    public sealed class FiltersEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        public static TheoryData<string> GetEndpoints => new()
        {
            "/api/filters/options",
            "/api/filters/conditions",
            "/api/filters/campuses",
            "/api/filters/price-ranges"
        };

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Theory]
        [MemberData(nameof(GetEndpoints))]
        public async Task GetEndpoint_NoToken_Returns200(string url)
        {
            var response = await factory.CreateAnonymousClient().GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Guards [AllowAnonymous] today; the expired-token tests below only start guarding it once #6 adds
        // JWT bearer and the fallback policy (until then no token is ever validated).
        [Fact]
        public void FilterEndpoints_AllRoutes_AreAllowAnonymous()
        {
            var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .Where(e => e.RoutePattern.RawText!.StartsWith("api/Filters", StringComparison.OrdinalIgnoreCase))
                .ToList();

            Assert.Equal(5, endpoints.Count);
            Assert.All(endpoints, e => Assert.NotNull(e.Metadata.GetMetadata<IAllowAnonymous>()));
        }

        [Theory]
        [MemberData(nameof(GetEndpoints))]
        public async Task GetEndpoint_ExpiredToken_StillReturns200(string url)
        {
            var response = await factory.CreateClient(TestTokenIssuer.Expired(Guid.NewGuid())).GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Validate_NoToken_Returns200()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/filters/validate", new { });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Validate_ExpiredToken_StillReturns200()
        {
            var response = await factory.CreateClient(TestTokenIssuer.Expired(Guid.NewGuid())).PostAsJsonAsync("/api/filters/validate", new { });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Options_SeededVocabulary_ReturnsEverySection()
        {
            var options = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>("/api/filters/options");

            Assert.Equal(["New", "LikeNew", "Good", "Fair", "Poor"], options.GetProperty("conditions").EnumerateArray().Select(c => c.GetProperty("value").GetString()));
            Assert.Equal(["Downtown", "North", "South"], options.GetProperty("campuses").EnumerateArray().Select(c => c.GetProperty("value").GetString()));
            Assert.Equal(4, options.GetProperty("priceRanges").GetArrayLength());
            Assert.Equal(6, options.GetProperty("categories").GetArrayLength());
        }

        [Fact]
        public async Task Validate_InvalidCriteria_ReturnsEveryErrorInOneResponse()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/filters/validate", new
            {
                minPrice = -5,
                maxPrice = -1,
                condition = "mint",
                categoryId = 999,
                campus = "moon"
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(body.GetProperty("isValid").GetBoolean());
            var errors = body.GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Equal(5, errors.Count);
            Assert.Contains("MinPrice cannot be negative.", errors);
            Assert.Contains("MaxPrice cannot be negative.", errors);
            Assert.Contains(errors, e => e!.StartsWith("Condition 'mint' is not valid."));
            Assert.Contains(errors, e => e!.StartsWith("Campus 'moon' is not valid."));
            Assert.Contains("Category 999 does not exist or is inactive.", errors);
        }

        [Fact]
        public async Task Validate_LowercaseValues_ReturnsNormalisedCriteria()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/filters/validate", new
            {
                minPrice = 10,
                maxPrice = 100,
                condition = "good",
                categoryId = 1,
                campus = "downtown"
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(body.GetProperty("isValid").GetBoolean());
            var normalized = body.GetProperty("normalized");
            Assert.Equal("Good", normalized.GetProperty("condition").GetString());
            Assert.Equal("Downtown", normalized.GetProperty("campus").GetString());
            Assert.Equal(1, normalized.GetProperty("categoryId").GetInt32());
        }
    }
}
