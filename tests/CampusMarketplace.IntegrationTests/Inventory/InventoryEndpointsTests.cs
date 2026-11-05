using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Inventory
{
    // The inventory endpoints through the production pipeline: public reads, inventory.write for reserve/release/sell,
    // catalog.admin for direct create and delete, and the status code of every business rule.
    [Collection(ApiCollection.Name)]
    public sealed class InventoryEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly Guid UnknownListing = Guid.Parse("00000000-0000-0000-0000-000000000001");

        private Guid seller;
        private Guid buyer;
        private Guid stranger;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = await CreateProfile();
            buyer = await CreateProfile();
            stranger = await CreateProfile();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Lifecycle_ReserveReleaseReserveSell_EndsSoldWithFourHistoryRows()
        {
            var listingId = await CreateListing();

            var reserved = await Reserve(listingId, buyer);
            Assert.Equal(HttpStatusCode.OK, reserved.StatusCode);
            Assert.Equal("Reserved", (await Body(reserved)).GetProperty("status").GetString());

            var released = await Post(listingId, "release", buyer);
            Assert.Equal(HttpStatusCode.OK, released.StatusCode);
            var afterRelease = await Body(released);
            Assert.Equal("Available", afterRelease.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, afterRelease.GetProperty("reservedByUserId").ValueKind);

            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var sold = await Post(listingId, "sell", seller);
            Assert.Equal(HttpStatusCode.OK, sold.StatusCode);
            var afterSale = await Body(sold);
            Assert.Equal("Sold", afterSale.GetProperty("status").GetString());
            Assert.Equal(buyer, afterSale.GetProperty("reservedByUserId").GetGuid());

            var history = (await Anonymous().GetFromJsonAsync<JsonElement>($"/api/inventory/{listingId}/history")).EnumerateArray().ToList();
            Assert.Equal(["Sold", "Reserved", "Available", "Reserved"], history.Select(row => row.GetProperty("toStatus").GetString()));
            Assert.Equal([seller, buyer, buyer, buyer], history.Select(row => row.GetProperty("changedByUserId").GetGuid()));
        }

        [Fact]
        public async Task SoldLockFlow_ReserveEditBuyerSellsSellerSellsEditAgain_LocksTheListingOnlyAfterTheSale()
        {
            var listingId = await CreateListing();
            var sellerClient = factory.CreateClient(TestTokenIssuer.Valid(seller, "listings.write"));

            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var editWhileReserved = await sellerClient.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (reserved)", 55m));
            Assert.Equal(HttpStatusCode.OK, editWhileReserved.StatusCode);
            Assert.Equal("TI-84 Plus calculator (reserved)", (await Body(editWhileReserved)).GetProperty("title").GetString());

            var buyerTriesToSell = await Post(listingId, "sell", buyer);
            Assert.Equal(HttpStatusCode.Forbidden, buyerTriesToSell.StatusCode);
            Assert.Equal("Reserved", (await Body(await Anonymous().GetAsync($"/api/inventory/{listingId}"))).GetProperty("status").GetString());

            Assert.Equal(HttpStatusCode.OK, (await Post(listingId, "sell", seller)).StatusCode);

            var editAfterSale = await sellerClient.PutAsJsonAsync($"/api/listings/{listingId}", ListingBody("TI-84 Plus calculator (sold)", 10m));
            Assert.Equal(HttpStatusCode.Conflict, editAfterSale.StatusCode);
            Assert.Equal("This listing has been sold and can no longer be edited.", (await Body(editAfterSale)).GetProperty("error").GetString());

            var listing = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings/{listingId}");
            Assert.Equal("TI-84 Plus calculator (reserved)", listing.GetProperty("title").GetString());
        }

        [Fact]
        public async Task Reserve_TokenWithOnlyMessagesWrite_Returns403AndTheItemStaysAvailable()
        {
            var listingId = await CreateListing();

            var response = await factory.CreateClient(TestTokenIssuer.Valid(buyer, "messages.write"))
                .PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Available", (await Body(await Anonymous().GetAsync($"/api/inventory/{listingId}"))).GetProperty("status").GetString());
        }

        [Fact]
        public async Task History_Anonymous_Returns200()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var response = await Anonymous().GetAsync($"/api/inventory/{listingId}/history");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(1, (await Body(response)).GetArrayLength());
        }

        [Fact]
        public async Task Reserve_BySeller_Returns400()
        {
            var listingId = await CreateListing();

            var response = await Reserve(listingId, seller);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Sellers cannot reserve their own item.", (await Body(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Reserve_AlreadyReserved_Returns409()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var response = await Reserve(listingId, stranger);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("Item is already reserved.", (await Body(response)).GetProperty("error").GetString());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(73)]
        public async Task Reserve_HoldHoursOutOfRange_Returns400(int holdHours)
        {
            var listingId = await CreateListing();

            var response = await Reserve(listingId, buyer, holdHours);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Reserve_AfterSale_Returns409()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Post(listingId, "sell", seller)).StatusCode);

            var response = await Reserve(listingId, buyer);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("Item already sold.", (await Body(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Release_ByAThirdUser_Returns403()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var response = await Post(listingId, "release", stranger);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.NotNull((await Body(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Release_BySeller_IsAllowed()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var response = await Post(listingId, "release", seller);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Release_NotReserved_Returns409()
        {
            var listingId = await CreateListing();

            var response = await Post(listingId, "release", seller);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Theory]
        [InlineData("buyer")]
        [InlineData("stranger")]
        public async Task Sell_ByANonSeller_Returns403(string who)
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);

            var response = await Post(listingId, "sell", who == "buyer" ? buyer : stranger);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Reserved", (await Body(await Anonymous().GetAsync($"/api/inventory/{listingId}"))).GetProperty("status").GetString());
        }

        [Fact]
        public async Task Sell_AlreadySold_Returns409()
        {
            var listingId = await CreateListing();
            Assert.Equal(HttpStatusCode.OK, (await Post(listingId, "sell", seller)).StatusCode);

            var response = await Post(listingId, "sell", seller);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Theory]
        [InlineData("reserve")]
        [InlineData("release")]
        [InlineData("sell")]
        public async Task Transition_UnknownListing_Returns404(string action)
        {
            var response = action == "reserve" ? await Reserve(UnknownListing, buyer) : await Post(UnknownListing, action, buyer);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task PublicReads_UnknownListing_Return404()
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/inventory/{UnknownListing}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/inventory/{UnknownListing}/history")).StatusCode);
        }

        [Fact]
        public async Task PublicReads_NoToken_Return200AndOnlyDtoFields()
        {
            var listingId = await CreateListing();

            var item = await Anonymous().GetAsync($"/api/inventory/{listingId}");
            var batch = await Anonymous().PostAsJsonAsync("/api/inventory/batch", new { listingIds = new[] { listingId } });
            var history = await Anonymous().GetAsync($"/api/inventory/{listingId}/history");

            Assert.Equal(HttpStatusCode.OK, item.StatusCode);
            Assert.Equal(HttpStatusCode.OK, batch.StatusCode);
            Assert.Equal(HttpStatusCode.OK, history.StatusCode);
            Assert.Equal(
                ["listingId", "reservedByUserId", "reservedUntil", "sellerId", "status", "updatedAt"],
                (await Body(item)).EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal(1, (await Body(batch)).GetArrayLength());
        }

        [Fact]
        public async Task Batch_UnknownIds_AreOmitted()
        {
            var listingId = await CreateListing();

            var response = await Anonymous().PostAsJsonAsync("/api/inventory/batch", new { listingIds = new[] { listingId, UnknownListing } });

            Assert.Equal(1, (await Body(response)).GetArrayLength());
        }

        [Theory]
        [InlineData("reserve")]
        [InlineData("release")]
        [InlineData("sell")]
        [InlineData("create")]
        [InlineData("delete")]
        public async Task ProtectedEndpoints_NoToken_Return401(string action)
        {
            var listingId = await CreateListing();

            var response = await Send(action, listingId, null);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }

        [Theory]
        [InlineData("reserve")]
        [InlineData("release")]
        [InlineData("sell")]
        [InlineData("create")]
        [InlineData("delete")]
        public async Task ProtectedEndpoints_ExpiredToken_Return401(string action)
        {
            var listingId = await CreateListing();

            var response = await Send(action, listingId, TestTokenIssuer.Expired(Guid.NewGuid(), "inventory.write", "catalog.admin"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("reserve")]
        [InlineData("release")]
        [InlineData("sell")]
        public async Task Transitions_TokenWithoutInventoryWrite_Return403(string action)
        {
            var listingId = await CreateListing();

            var response = await Send(action, listingId, TestTokenIssuer.Valid(buyer, "listings.write", "catalog.admin"));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Theory]
        [InlineData("create")]
        [InlineData("delete")]
        public async Task CatalogAdminEndpoints_WithInventoryWrite_Return403(string action)
        {
            var listingId = await CreateListing();

            var response = await Send(action, listingId, TestTokenIssuer.Valid(seller, "inventory.write", "listings.write"));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Anonymous().GetAsync($"/api/inventory/{listingId}")).StatusCode);
        }

        [Fact]
        public async Task Create_AsAdminForANewListing_Returns201WithLocation()
        {
            var listingId = Guid.NewGuid();
            var admin = Guid.NewGuid();

            var response = await Send("create", listingId, TestTokenIssuer.Valid(admin, "catalog.admin"));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.EndsWith($"/api/Inventory/{listingId}", response.Headers.Location!.AbsolutePath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(admin, (await Body(response)).GetProperty("sellerId").GetGuid());
        }

        [Fact]
        public async Task Create_ListingAlreadyHasAvailability_Returns409()
        {
            var listingId = await CreateListing();

            var response = await Send("create", listingId, TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task Create_EmptyListingId_Returns400()
        {
            var response = await Send("create", Guid.Empty, TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Delete_AsAdmin_Returns204ThenTheRowIsGone()
        {
            var listingId = await CreateListing();

            var deleted = await Send("delete", listingId, TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));

            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/inventory/{listingId}")).StatusCode);
        }

        [Fact]
        public async Task Delete_UnknownListing_Returns404()
        {
            var response = await Send("delete", UnknownListing, TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        private HttpClient Anonymous()
        {
            return factory.CreateAnonymousClient();
        }

        private static async Task<JsonElement> Body(HttpResponseMessage response)
        {
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        private Task<HttpResponseMessage> Reserve(Guid listingId, Guid caller, int holdHours = 24)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(caller, "inventory.write")).PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours });
        }

        private Task<HttpResponseMessage> Post(Guid listingId, string action, Guid caller)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(caller, "inventory.write")).PostAsync($"/api/inventory/{listingId}/{action}", null);
        }

        private Task<HttpResponseMessage> Send(string action, Guid listingId, string? token)
        {
            var client = token is null ? Anonymous() : factory.CreateClient(token);
            return action switch
            {
                "reserve" => client.PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 }),
                "release" => client.PostAsync($"/api/inventory/{listingId}/release", null),
                "sell" => client.PostAsync($"/api/inventory/{listingId}/sell", null),
                "create" => client.PostAsJsonAsync("/api/inventory", new { listingId }),
                "delete" => client.DeleteAsync($"/api/inventory/{listingId}"),
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
            };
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

        private async Task<Guid> CreateProfile()
        {
            var id = Guid.NewGuid();
            var response = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"))
                .PostAsJsonAsync("/api/users", new { firstName = "Test", lastName = "User", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return id;
        }

        private async Task<Guid> CreateListing()
        {
            var response = await factory.CreateClient(TestTokenIssuer.Valid(seller, "listings.write")).PostAsJsonAsync("/api/listings", new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await Body(response)).GetProperty("id").GetGuid();
        }
    }
}
