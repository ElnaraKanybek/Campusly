using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests
{
    [Collection(ApiCollection.Name)]
    public sealed class ApiTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly string[] CallerScopes = [Scopes.UsersWrite, Scopes.ListingsWrite, Scopes.InventoryWrite];

        private readonly HttpClient client = factory.CreateAnonymousClient();

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Health_DatabaseReachable_ReturnsHealthy()
        {
            var response = await client.GetAsync("/health");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Healthy", body.GetProperty("status").GetString());
        }

        [Fact]
        public async Task GetCategories_FreshDatabase_ReturnsSeededCategories()
        {
            var categories = await client.GetFromJsonAsync<JsonElement>("/api/categories");

            Assert.Equal(6, categories.GetArrayLength());
        }

        [Fact]
        public async Task UpdateListing_AfterSale_Returns409()
        {
            var sellerId = await CreateUser("seller");
            var buyerId = await CreateUser("buyer");
            var listingId = await CreateListing(sellerId);

            var reserve = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/reserve", buyerId, new { holdHours = 24 });
            Assert.Equal(HttpStatusCode.OK, reserve.StatusCode);

            var editWhileReserved = await Send(HttpMethod.Put, $"/api/listings/{listingId}", sellerId, ListingBody("TI-84 Plus calculator (reserved)", 55m));
            Assert.Equal(HttpStatusCode.OK, editWhileReserved.StatusCode);

            var sell = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/sell", sellerId);
            Assert.Equal(HttpStatusCode.OK, sell.StatusCode);

            var editAfterSale = await Send(HttpMethod.Put, $"/api/listings/{listingId}", sellerId, ListingBody("TI-84 Plus calculator (sold)", 10m));
            Assert.Equal(HttpStatusCode.Conflict, editAfterSale.StatusCode);
            var error = await editAfterSale.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("This listing has been sold and can no longer be edited.", error.GetProperty("error").GetString());
        }

        private async Task<Guid> CreateUser(string firstName)
        {
            var response = await Send(HttpMethod.Post, "/api/users", Guid.NewGuid(), new
            {
                firstName,
                lastName = "Tester",
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        private async Task<Guid> CreateListing(Guid sellerId)
        {
            var response = await Send(HttpMethod.Post, "/api/listings", sellerId, new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        private Task<HttpResponseMessage> Send(HttpMethod method, string url, Guid caller, object? body = null)
        {
            var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Authorization = new("Bearer", TestTokenIssuer.Valid(caller, CallerScopes));
            return client.SendAsync(request);
        }

        private static object ListingBody(string title, decimal price)
        {
            return new
            {
                title,
                description = "Works perfectly, new batteries.",
                price,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            };
        }
    }
}
