using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests
{
    [Collection(ApiCollection.Name)]
    public sealed class ApiTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private const string SellerScopes = "users.write listings.write inventory.write";
        private const string BuyerScopes = "users.write inventory.write";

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
            // Category reads become [AllowAnonymous] in #7; until then the fallback policy needs a signed-in caller.
            var categories = await As(Guid.NewGuid()).GetFromJsonAsync<JsonElement>("/api/categories");

            Assert.Equal(6, categories.GetArrayLength());
        }

        [Fact]
        public async Task UpdateListing_AfterSale_Returns409()
        {
            var seller = As(Guid.NewGuid(), SellerScopes);
            var buyer = As(Guid.NewGuid(), BuyerScopes);
            await CreateProfile(seller, "Riley");
            await CreateProfile(buyer, "Sam");
            var listingId = await CreateListing(seller);

            var reserve = await buyer.PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 });
            Assert.Equal(HttpStatusCode.OK, reserve.StatusCode);

            var editWhileReserved = await seller.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (reserved)", 55m));
            Assert.Equal(HttpStatusCode.OK, editWhileReserved.StatusCode);

            var sell = await seller.PostAsync($"/api/inventory/{listingId}/sell", null);
            Assert.Equal(HttpStatusCode.OK, sell.StatusCode);

            var editAfterSale = await seller.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (sold)", 10m));
            Assert.Equal(HttpStatusCode.Conflict, editAfterSale.StatusCode);
            var error = await editAfterSale.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("This listing has been sold and can no longer be edited.", error.GetProperty("error").GetString());
        }

        private HttpClient As(Guid userId, string scopes = "")
        {
            return factory.CreateClient(TestTokenIssuer.Valid(userId, scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        }

        private static async Task CreateProfile(HttpClient caller, string firstName)
        {
            var response = await caller.PostAsJsonAsync("/api/users", new { firstName, lastName = "Tester", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        private static async Task<Guid> CreateListing(HttpClient seller)
        {
            var response = await seller.PostAsJsonAsync("/api/listings", ListingBody("TI-84 Plus calculator", 60m));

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
