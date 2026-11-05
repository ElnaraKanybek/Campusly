using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Categories
{
    [Collection(ApiCollection.Name)]
    public sealed class CategoriesEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly object NewCategory = new { name = "Sports Gear", description = "Bikes and rackets" };

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        private HttpClient Admin()
        {
            return factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));
        }

        [Fact]
        public async Task Get_Anonymous_Returns200WithSeededCategories()
        {
            var response = await factory.CreateAnonymousClient().GetAsync("/api/categories");
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(6, body.GetArrayLength());
        }

        [Fact]
        public async Task GetById_UnknownId_Returns404()
        {
            var response = await factory.CreateAnonymousClient().GetAsync("/api/categories/9999");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Post_AdminToken_Returns201WithSlug()
        {
            var response = await Admin().PostAsJsonAsync("/api/categories", NewCategory);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("sports-gear", body.GetProperty("slug").GetString());
            Assert.NotNull(response.Headers.Location);
        }

        [Fact]
        public async Task Post_NoToken_Returns401()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/categories", NewCategory);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Post_ExpiredAdminToken_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.Expired(Guid.NewGuid(), "catalog.admin"));

            var response = await client.PostAsJsonAsync("/api/categories", NewCategory);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Post_ListingsWriteToken_Returns403()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "listings.write"));

            var response = await client.PostAsJsonAsync("/api/categories", NewCategory);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Put_And_Delete_NonAdminToken_Return403()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "listings.write"));

            var put = await client.PutAsJsonAsync("/api/categories/1", new { name = "Books", description = "", isActive = true });
            var delete = await client.DeleteAsync("/api/categories/1");

            Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        }

        [Fact]
        public async Task Post_DuplicateNameDifferentCase_Returns409WithError()
        {
            var response = await Admin().PostAsJsonAsync("/api/categories", new { name = "BOOKS", description = "" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.True(body.TryGetProperty("error", out _));
        }

        [Fact]
        public async Task Post_InvalidName_Returns400WithError()
        {
            var response = await Admin().PostAsJsonAsync("/api/categories", new { name = "!!!", description = "" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True(body.TryGetProperty("error", out _));
        }

        [Fact]
        public async Task Put_AdminToken_Returns200AndUnknownIdReturns404()
        {
            var admin = Admin();
            var created = await (await admin.PostAsJsonAsync("/api/categories", NewCategory)).Content.ReadFromJsonAsync<JsonElement>();
            var id = created.GetProperty("id").GetInt32();

            var updated = await admin.PutAsJsonAsync($"/api/categories/{id}", new { name = "Sports Equipment", description = "", isActive = true });
            var missing = await admin.PutAsJsonAsync("/api/categories/9999", new { name = "Whatever", description = "", isActive = true });

            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            Assert.Equal("sports-equipment", (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString());
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        [Fact]
        public async Task Delete_AdminToken_Returns204AndUnknownIdReturns404()
        {
            var admin = Admin();
            var created = await (await admin.PostAsJsonAsync("/api/categories", NewCategory)).Content.ReadFromJsonAsync<JsonElement>();
            var id = created.GetProperty("id").GetInt32();

            var deleted = await admin.DeleteAsync($"/api/categories/{id}");
            var missing = await admin.DeleteAsync("/api/categories/9999");

            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        [Fact]
        public async Task Delete_RetiredCategory_DisappearsFromListButListingStaysReadable()
        {
            var admin = Admin();
            var created = await (await admin.PostAsJsonAsync("/api/categories", NewCategory)).Content.ReadFromJsonAsync<JsonElement>();
            var categoryId = created.GetProperty("id").GetInt32();

            var seller = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.write", "listings.write", "inventory.write"));
            var profile = await seller.PostAsJsonAsync("/api/users", new { firstName = "Sam", lastName = "Seller", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, profile.StatusCode);
            var listing = await seller.PostAsJsonAsync("/api/listings", new
            {
                title = "Used bike",
                description = "Rides fine.",
                price = 80m,
                condition = "Good",
                categoryId,
                campus = "Downtown"
            });
            Assert.Equal(HttpStatusCode.Created, listing.StatusCode);
            var listingId = (await listing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/categories/{categoryId}")).StatusCode);

            var anonymous = factory.CreateAnonymousClient();
            var active = await anonymous.GetFromJsonAsync<JsonElement>("/api/categories");
            var all = await anonymous.GetFromJsonAsync<JsonElement>("/api/categories?includeInactive=true");
            var read = await anonymous.GetAsync($"/api/listings/{listingId}");

            Assert.DoesNotContain(active.EnumerateArray(), c => c.GetProperty("id").GetInt32() == categoryId);
            Assert.Contains(all.EnumerateArray(), c => c.GetProperty("id").GetInt32() == categoryId);
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        }
    }
}
