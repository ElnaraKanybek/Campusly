using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Data.Context;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Listings
{
    // The listing endpoints as a client sees them: public reads, listings.write for changes, and the status code
    // of every failure. Who may change which listing is covered separately in ListingOwnershipTests.
    [Collection(ApiCollection.Name)]
    public sealed class ListingsEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private Guid seller;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = await CreateProfile();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Post_ValidListing_Returns201WithLocationAndOnlyDtoFields()
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", Body("  TI-84 Plus calculator  "));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var body = await Json(response);
            Assert.EndsWith($"/api/Listings/{body.GetProperty("id").GetGuid()}", response.Headers.Location!.AbsolutePath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("TI-84 Plus calculator", body.GetProperty("title").GetString());
            Assert.Equal(
                ["campus", "categoryId", "condition", "createdAt", "description", "id", "price", "sellerId", "title", "updatedAt"],
                body.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal("Good", body.GetProperty("condition").GetString());
        }

        [Fact]
        public async Task Put_ValidChange_Returns200WithTheNewValues()
        {
            var id = await CreateListing(seller);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Better title", 45.50m));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await Json(response);
            Assert.Equal("Better title", body.GetProperty("title").GetString());
            Assert.Equal(45.50m, body.GetProperty("price").GetDecimal());
            Assert.Equal(seller, body.GetProperty("sellerId").GetGuid());
        }

        [Fact]
        public async Task Delete_BySeller_Returns204WithNoBody()
        {
            var id = await CreateListing(seller);

            var response = await As(seller).DeleteAsync($"/api/listings/{id}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(0, response.Content.Headers.ContentLength ?? 0);
        }

        // ----- public reads -----

        [Fact]
        public async Task Get_List_NoToken_Returns200()
        {
            await CreateListing(seller);

            var response = await Anonymous().GetAsync("/api/listings");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(1, (await Json(response)).GetArrayLength());
        }

        [Fact]
        public async Task Get_ById_NoToken_Returns200ForAKnownListingAnd404ForAnUnknownOne()
        {
            var id = await CreateListing(seller);

            Assert.Equal(HttpStatusCode.OK, (await Anonymous().GetAsync($"/api/listings/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/listings/{Guid.NewGuid()}")).StatusCode);
        }

        [Fact]
        public async Task Get_List_FiltersBySellerCategoryAndCampusTogether()
        {
            var other = await CreateProfile();
            var match = await CreateListing(seller, categoryId: 2, campus: "North");
            await CreateListing(seller, categoryId: 2, campus: "Downtown");
            await CreateListing(seller, categoryId: 3, campus: "North");
            await CreateListing(other, categoryId: 2, campus: "North");

            var bySeller = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings?sellerId={seller}");
            var combined = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings?sellerId={seller}&categoryId=2&campus=North");

            Assert.Equal(3, bySeller.GetArrayLength());
            Assert.Equal(match, Assert.Single(combined.EnumerateArray()).GetProperty("id").GetGuid());
        }

        // ----- authentication and scopes -----

        [Theory]
        [InlineData("post")]
        [InlineData("put")]
        [InlineData("delete")]
        public async Task WriteEndpoints_NoToken_Return401WithABearerChallenge(string action)
        {
            var id = await CreateListing(seller);

            var response = await Send(action, id, Anonymous());

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }

        [Theory]
        [InlineData("post", "wrong-issuer")]
        [InlineData("put", "wrong-issuer")]
        [InlineData("delete", "wrong-issuer")]
        [InlineData("post", "expired")]
        [InlineData("put", "expired")]
        [InlineData("delete", "expired")]
        public async Task WriteEndpoints_RejectedToken_Return401(string action, string kind)
        {
            var id = await CreateListing(seller);
            var token = kind == "wrong-issuer" ? TestTokenIssuer.WrongIssuer(seller, "listings.write") : TestTokenIssuer.Expired(seller, "listings.write");

            var response = await Send(action, id, factory.CreateClient(token));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("post", "messages.write")]
        [InlineData("put", "messages.write")]
        [InlineData("delete", "messages.write")]
        [InlineData("post", "catalog.admin")]
        [InlineData("put", "catalog.admin")]
        [InlineData("delete", "catalog.admin")]
        public async Task WriteEndpoints_TokenWithoutListingsWrite_Return403AndNothingChanges(string action, string scope)
        {
            var id = await CreateListing(seller);
            var client = factory.CreateClient(TestTokenIssuer.Valid(seller, scope));

            var response = await Send(action, id, client);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var all = await Anonymous().GetFromJsonAsync<JsonElement>("/api/listings");
            Assert.Equal(1, all.GetArrayLength());
            Assert.Equal("TI-84 Plus calculator", all.EnumerateArray().Single().GetProperty("title").GetString());
        }

        // ----- validation -----

        [Theory]
        [InlineData("ab", 10, "Title must be between 3 and 100 characters.")]
        [InlineData("   ", 10, "Title must be between 3 and 100 characters.")]
        [InlineData("Valid title", -1, "Price must be between 0 and 100000.")]
        [InlineData("Valid title", 100001, "Price must be between 0 and 100000.")]
        public async Task Post_InvalidValues_Return400WithAnErrorMessage(string title, decimal price, string message)
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", Body(title, price));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(message, (await Json(response)).GetProperty("error").GetString());
            Assert.Equal(0, (await Anonymous().GetFromJsonAsync<JsonElement>("/api/listings")).GetArrayLength());
        }

        [Fact]
        public async Task Post_BlankCampus_Returns400()
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", Body("Valid title") with { Campus = "  " });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("Campus", (await Json(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Post_UnknownCondition_Returns400()
        {
            var response = await As(seller).PostAsJsonAsync("/api/listings", new
            {
                title = "Valid title",
                description = "Works",
                price = 10m,
                condition = "Pristine",
                categoryId = 1,
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Put_InvalidValues_Return400AndTheListingIsUnchanged()
        {
            var id = await CreateListing(seller);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("ab"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotNull((await Json(response)).GetProperty("error").GetString());
            var listing = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings/{id}");
            Assert.Equal("TI-84 Plus calculator", listing.GetProperty("title").GetString());
        }

        [Fact]
        public async Task Put_MovingToAnUnknownCategory_Returns400()
        {
            var id = await CreateListing(seller);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("TI-84 Plus calculator") with { CategoryId = 9999 });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Put_TitleOfExactlyThreeAndOneHundredCharacters_IsAccepted()
        {
            var id = await CreateListing(seller);

            Assert.Equal(HttpStatusCode.OK, (await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("abc"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body(new string('x', 100)))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body(new string('x', 101)))).StatusCode);
        }

        [Fact]
        public async Task SoftDeletedListing_Returns404ForReadsAndEdits()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.NoContent, (await As(seller).DeleteAsync($"/api/listings/{id}")).StatusCode);

            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/listings/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Back from the dead"))).StatusCode);
        }

        // ----- the sold lock, end to end -----

        [Fact]
        public async Task SoldLock_CreateReserveSellThenEdit_Returns409AndNothingChanges()
        {
            var buyer = await CreateProfile();
            var id = await CreateListing(seller);
            var before = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings/{id}");
            Assert.Equal(HttpStatusCode.OK, (await Reserve(id, buyer)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Edited after the sale", 1m));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("This listing has been sold and can no longer be edited.", (await Json(response)).GetProperty("error").GetString());
            var after = await Anonymous().GetFromJsonAsync<JsonElement>($"/api/listings/{id}");
            Assert.Equal(before.GetRawText(), after.GetRawText());
        }

        [Fact]
        public async Task SoldLock_SoldStraightFromAvailable_StillLocks()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            Assert.Equal(HttpStatusCode.Conflict, (await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Edited after the sale", 60m))).StatusCode);
        }

        [Fact]
        public async Task SoldLock_EveryKindOfEdit_IsRefused()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            var priceOnly = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("TI-84 Plus calculator", 1m));
            var categoryOnly = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("TI-84 Plus calculator") with { CategoryId = 2 });
            var campusOnly = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("TI-84 Plus calculator") with { Campus = "North" });

            Assert.Equal(HttpStatusCode.Conflict, priceOnly.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, categoryOnly.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, campusOnly.StatusCode);
        }

        [Fact]
        public async Task SoldLock_InvalidBodyOnASoldListing_IsReportedAs400BeforeTheLock()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("ab"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task SoldLock_ReserveThenReleaseThenEdit_IsAllowed()
        {
            var buyer = await CreateProfile();
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Reserve(id, buyer)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Release(id, buyer)).StatusCode);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Edited after a release", 40m));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task SoldLock_HoldThatExpiredBeforeAnySale_StaysEditable()
        {
            var buyer = await CreateProfile();
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Reserve(id, buyer)).StatusCode);
            await ExpireHold(id);

            var response = await As(seller).PutAsJsonAsync($"/api/listings/{id}", Body("Edited after the hold lapsed", 40m));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task SoldLock_OnlyLocksTheSoldListing_TheSellersOtherListingsStayEditable()
        {
            var sold = await CreateListing(seller);
            var other = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(sold, seller)).StatusCode);

            Assert.Equal(HttpStatusCode.Conflict, (await As(seller).PutAsJsonAsync($"/api/listings/{sold}", Body("Sold one", 1m))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await As(seller).PutAsJsonAsync($"/api/listings/{other}", Body("Unsold one", 1m))).StatusCode);
        }

        [Fact]
        public async Task SoldLock_SoldListing_StaysPubliclyReadableAndListed()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await Anonymous().GetAsync($"/api/listings/{id}")).StatusCode);
            var list = await Anonymous().GetFromJsonAsync<JsonElement>("/api/listings");
            Assert.Contains(list.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        }

        [Fact]
        public async Task SoldLock_SellerCanStillDeleteASoldListing_AndItsAvailabilityGoesWithIt()
        {
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            var response = await As(seller).DeleteAsync($"/api/listings/{id}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/listings/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"/api/inventory/{id}")).StatusCode);
        }

        [Fact]
        public async Task SoldLock_DoesNotChangeWhoMayEdit_AStrangerStillGets403NotConflict()
        {
            var stranger = await CreateProfile();
            var id = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Sell(id, seller)).StatusCode);

            var response = await As(stranger).PutAsJsonAsync($"/api/listings/{id}", Body("Not mine", 1m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        private Task<HttpResponseMessage> Reserve(Guid listingId, Guid buyer)
        {
            return Inventory(buyer).PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 });
        }

        private Task<HttpResponseMessage> Release(Guid listingId, Guid user)
        {
            return Inventory(user).PostAsync($"/api/inventory/{listingId}/release", null);
        }

        private Task<HttpResponseMessage> Sell(Guid listingId, Guid user)
        {
            return Inventory(user).PostAsync($"/api/inventory/{listingId}/sell", null);
        }

        private HttpClient Inventory(Guid user)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(user, "inventory.write"));
        }

        private async Task ExpireHold(Guid listingId)
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            var item = await context.Availabilities.SingleAsync(a => a.ListingId == listingId);
            item.ReservedUntil = DateTime.UtcNow.AddMinutes(-5);
            await context.SaveChangesAsync();
        }

        private sealed record ListingBody(string Title, string Description, decimal Price, string Condition, int CategoryId, string Campus);

        private static ListingBody Body(string title, decimal price = 60m)
        {
            return new ListingBody(title, "Works perfectly, new batteries.", price, "Good", 1, "Downtown");
        }

        private Task<HttpResponseMessage> Send(string action, Guid id, HttpClient client)
        {
            return action switch
            {
                "post" => client.PostAsJsonAsync("/api/listings", Body("Another listing")),
                "put" => client.PutAsJsonAsync($"/api/listings/{id}", Body("Edited title")),
                "delete" => client.DeleteAsync($"/api/listings/{id}"),
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
            };
        }

        private HttpClient As(Guid user)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(user, "listings.write"));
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

        private async Task<Guid> CreateListing(Guid owner, int categoryId = 1, string campus = "Downtown")
        {
            var response = await As(owner).PostAsJsonAsync("/api/listings", Body("TI-84 Plus calculator") with { CategoryId = categoryId, Campus = campus });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await Json(response)).GetProperty("id").GetGuid();
        }
    }
}
