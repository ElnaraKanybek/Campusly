using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.IntegrationTests
{
    public sealed class ApiTests(CampusMarketplaceApiFactory factory) : IClassFixture<CampusMarketplaceApiFactory>
    {
        private readonly HttpClient client = factory.CreateClient();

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

            var reserve = await client.PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { buyerId, holdHours = 24 });
            Assert.Equal(HttpStatusCode.OK, reserve.StatusCode);

            var editWhileReserved = await client.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (reserved)", 55m));
            Assert.Equal(HttpStatusCode.OK, editWhileReserved.StatusCode);

            var sell = await client.PostAsJsonAsync($"/api/inventory/{listingId}/sell", new { actingUserId = sellerId });
            Assert.Equal(HttpStatusCode.OK, sell.StatusCode);

            var editAfterSale = await client.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (sold)", 10m));
            Assert.Equal(HttpStatusCode.Conflict, editAfterSale.StatusCode);
            var error = await editAfterSale.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("This listing has been sold and can no longer be edited.", error.GetProperty("error").GetString());
        }

        private async Task<Guid> CreateUser(string firstName)
        {
            var response = await client.PostAsJsonAsync("/api/users", new
            {
                email = $"{firstName}.{Guid.NewGuid():N}@example.edu",
                firstName,
                lastName = "Tester",
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        private async Task<Guid> CreateListing(Guid sellerId)
        {
            var response = await client.PostAsJsonAsync("/api/listings", new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                sellerId,
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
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
