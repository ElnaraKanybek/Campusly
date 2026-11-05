using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Listings
{
    // Who may change a listing, through the real pipeline: a listing belongs to the seller who posted it,
    // and everyone else gets 403 (never a 500, and never a silent success).
    [Collection(ApiCollection.Name)]
    public sealed class ListingOwnershipTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private Guid seller;
        private Guid otherSeller;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = await CreateProfile();
            otherSeller = await CreateProfile();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Update_ByAnotherSeller_Returns403AndTheListingIsUnchanged()
        {
            var listingId = await CreateListing(seller, "Original title");

            var response = await As(otherSeller).PutAsJsonAsync($"/api/listings/{listingId}", Body("Hijacked title", 1m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Only the seller can change this listing.", (await Json(response)).GetProperty("error").GetString());
            var listing = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings/{listingId}");
            Assert.Equal("Original title", listing.GetProperty("title").GetString());
            Assert.Equal(60m, listing.GetProperty("price").GetDecimal());
        }

        [Fact]
        public async Task Update_ByTheSeller_Returns200()
        {
            var listingId = await CreateListing(seller, "Original title");

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{listingId}", Body("Better title", 55m));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Better title", (await Json(response)).GetProperty("title").GetString());
        }

        [Fact]
        public async Task Update_ByAnotherSellerOnASoldListing_Returns403NotConflict()
        {
            var listingId = await CreateListing(seller, "Sold item");
            Assert.Equal(HttpStatusCode.OK, (await As(seller, "inventory.write").PostAsync($"/api/inventory/{listingId}/sell", null)).StatusCode);

            var response = await As(otherSeller).PutAsJsonAsync($"/api/listings/{listingId}", Body("Hijacked", 1m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Update_BySellerOfASoldListing_Returns409()
        {
            var listingId = await CreateListing(seller, "Sold item");
            Assert.Equal(HttpStatusCode.OK, (await As(seller, "inventory.write").PostAsync($"/api/inventory/{listingId}/sell", null)).StatusCode);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{listingId}", Body("Edited after sale", 1m));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task Update_ReservedListing_StaysEditableBySeller()
        {
            var listingId = await CreateListing(seller, "Reserved item");
            var buyer = await CreateProfile();
            Assert.Equal(HttpStatusCode.OK, (await As(buyer, "inventory.write").PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 })).StatusCode);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{listingId}", Body("Edited while reserved", 50m));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Update_UnknownListing_Returns404ForAnyone()
        {
            var response = await As(otherSeller).PutAsJsonAsync($"/api/listings/{Guid.NewGuid()}", Body("Anything", 1m));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Delete_ByAnotherSeller_Returns403AndTheListingStays()
        {
            var listingId = await CreateListing(seller, "Keep me");

            var response = await As(otherSeller).DeleteAsync($"/api/listings/{listingId}");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Anonymous().GetAsync($"/api/listings/{listingId}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Anonymous().GetAsync($"/api/inventory/{listingId}")).StatusCode);
        }

        [Fact]
        public async Task Delete_BySeller_Returns204AndRemovesTheListingAndItsAvailability()
        {
            var listingId = await CreateListing(seller, "Remove me");

            var response = await As(seller).DeleteAsync($"/api/listings/{listingId}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/listings/{listingId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/inventory/{listingId}")).StatusCode);
            var all = await Anonymous().GetFromJsonAsync<JsonElement>("/api/listings");
            Assert.DoesNotContain(all.EnumerateArray(), item => item.GetProperty("id").GetGuid() == listingId);
        }

        [Fact]
        public async Task Delete_UnknownOrAlreadyDeleted_Returns404()
        {
            var listingId = await CreateListing(seller, "Once");
            Assert.Equal(HttpStatusCode.NoContent, (await As(seller).DeleteAsync($"/api/listings/{listingId}")).StatusCode);

            Assert.Equal(HttpStatusCode.NotFound, (await As(seller).DeleteAsync($"/api/listings/{listingId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await As(seller).DeleteAsync($"/api/listings/{Guid.NewGuid()}")).StatusCode);
        }

        [Fact]
        public async Task Create_WithoutAProfile_Returns404WithAHint()
        {
            var noProfile = Guid.NewGuid();

            var response = await As(noProfile).PostAsJsonAsync("/api/listings", Body("No profile yet", 10m));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("POST /api/users", (await Json(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Create_WritesTheAvailabilityRecordAsAvailableForTheSeller()
        {
            var listingId = await CreateListing(seller, "Fresh listing");

            var availability = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/inventory/{listingId}");

            Assert.Equal("Available", availability.GetProperty("status").GetString());
            Assert.Equal(seller, availability.GetProperty("sellerId").GetGuid());
        }

        [Fact]
        public async Task Create_UnknownCategory_Returns400AndLeavesNothingBehind()
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", Body("Bad category", 10m) with { CategoryId = 9999 });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var all = await Anonymous().GetFromJsonAsync<JsonElement>("/api/listings");
            Assert.Equal(0, all.GetArrayLength());
        }

        [Fact]
        public async Task Create_SellerFromTheTokenEvenIfTheBodyNamesSomeoneElse()
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", new
            {
                title = "Mine",
                description = "Works",
                price = 10m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown",
                sellerId = otherSeller
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(seller, (await Json(response)).GetProperty("sellerId").GetGuid());
        }

        private sealed record ListingBody(string Title, string Description, decimal Price, string Condition, int CategoryId, string Campus);

        private static ListingBody Body(string title, decimal price)
        {
            return new ListingBody(title, "Works perfectly, new batteries.", price, "Good", 1, "Downtown");
        }

        private HttpClient As(Guid user, params string[] scopes)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(user, scopes.Length == 0 ? ["listings.write"] : scopes));
        }

        private HttpClient Anonymous()
        {
            return factory.CreateAnonymousClient();
        }

        private static async Task<JsonElement> Json(HttpResponseMessage response)
        {
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        private async Task<Guid> CreateProfile()
        {
            var id = Guid.NewGuid();
            var response = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"))
                .PostAsJsonAsync("/api/users", new { firstName = "Test", lastName = "User", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return id;
        }

        private async Task<Guid> CreateListing(Guid owner, string title)
        {
            var response = await As(owner).PostAsJsonAsync("/api/listings", Body(title, 60m));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await Json(response)).GetProperty("id").GetGuid();
        }
    }
}
