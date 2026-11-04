using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Services;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Inventory
{
    // Runs against the real database, because row-version concurrency and lazy expiry cannot be proven with substitutes.
    [Collection(ApiCollection.Name)]
    public sealed class InventoryConcurrencyTests(CampusApiFactory factory) : IAsyncLifetime
    {
        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Update_TwoWritersLoadedTheSameRow_SecondOneIsRejected()
        {
            var listingId = await CreateListing(await CreateProfile());
            using var first = factory.Services.CreateScope();
            using var second = factory.Services.CreateScope();
            var firstRepository = first.ServiceProvider.GetRequiredService<IInventoryRepository>();
            var secondRepository = second.ServiceProvider.GetRequiredService<IInventoryRepository>();
            var itemSeenByFirst = (await firstRepository.GetById(listingId))!;
            var itemSeenBySecond = (await secondRepository.GetById(listingId))!;
            var now = DateTime.UtcNow;

            await firstRepository.Update(itemSeenByFirst, AvailabilityRules.Reserve(itemSeenByFirst, Guid.NewGuid(), 24, now));

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                secondRepository.Update(itemSeenBySecond, AvailabilityRules.Reserve(itemSeenBySecond, Guid.NewGuid(), 24, now)));
        }

        [Fact]
        public async Task Reserve_TwoBuyersAtTheSameTime_OnlyOneSucceeds()
        {
            var seller = await CreateProfile();
            var firstBuyer = await CreateProfile();
            var secondBuyer = await CreateProfile();

            for (var round = 0; round < 5; round++)
            {
                var listingId = await CreateListing(seller);

                var responses = await Task.WhenAll(Reserve(listingId, firstBuyer), Reserve(listingId, secondBuyer));

                var statuses = responses.Select(response => response.StatusCode).OrderBy(status => (int)status).ToList();
                Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses);

                var item = await Read(listingId);
                var winner = responses[0].StatusCode == HttpStatusCode.OK ? firstBuyer : secondBuyer;
                Assert.Equal(winner, item.GetProperty("reservedByUserId").GetGuid());
            }
        }

        [Fact]
        public async Task Read_ExpiredHold_IsReleasedAndRecordedBeforeItIsReturned()
        {
            var seller = await CreateProfile();
            var buyer = await CreateProfile();
            var listingId = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);
            await ExpireHold(listingId);

            var item = await Read(listingId);
            var history = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/inventory/{listingId}/history");

            Assert.Equal("Available", item.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("reservedByUserId").ValueKind);
            var newest = history.EnumerateArray().First();
            Assert.Equal("Reserved", newest.GetProperty("fromStatus").GetString());
            Assert.Equal("Available", newest.GetProperty("toStatus").GetString());
            Assert.Equal(JsonValueKind.Null, newest.GetProperty("changedByUserId").ValueKind);
        }

        [Fact]
        public async Task History_ExpiredHold_ShowsTheReleaseWithoutAnyOtherCallFirst()
        {
            var seller = await CreateProfile();
            var buyer = await CreateProfile();
            var listingId = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, buyer)).StatusCode);
            await ExpireHold(listingId);

            var history = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/inventory/{listingId}/history");

            Assert.Equal("Available", history.EnumerateArray().First().GetProperty("toStatus").GetString());
        }

        [Fact]
        public async Task Reserve_AfterTheHoldExpired_NextBuyerGetsTheItem()
        {
            var seller = await CreateProfile();
            var firstBuyer = await CreateProfile();
            var secondBuyer = await CreateProfile();
            var listingId = await CreateListing(seller);
            Assert.Equal(HttpStatusCode.OK, (await Reserve(listingId, firstBuyer)).StatusCode);
            await ExpireHold(listingId);

            var response = await Reserve(listingId, secondBuyer);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(secondBuyer, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reservedByUserId").GetGuid());
        }

        [Fact]
        public async Task Batch_EmptyList_Returns400()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/inventory/batch", new { listingIds = Array.Empty<Guid>() });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Batch_MoreThan100Ids_Returns400()
        {
            var ids = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray();

            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/inventory/batch", new { listingIds = ids });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Batch_ExactlyOneHundredIds_Returns200()
        {
            var ids = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToArray();

            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/inventory/batch", new { listingIds = ids });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        private async Task ExpireHold(Guid listingId)
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            var item = await context.Availabilities.SingleAsync(a => a.ListingId == listingId);
            item.ReservedUntil = DateTime.UtcNow.AddMinutes(-5);
            await context.SaveChangesAsync();
        }

        private async Task<JsonElement> Read(Guid listingId)
        {
            return await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/inventory/{listingId}");
        }

        private Task<HttpResponseMessage> Reserve(Guid listingId, Guid buyer)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(buyer, "inventory.write")).PostAsJsonAsync($"/api/inventory/{listingId}/reserve", new { holdHours = 24 });
        }

        private async Task<Guid> CreateProfile()
        {
            var id = Guid.NewGuid();
            var response = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"))
                .PostAsJsonAsync("/api/users", new { firstName = "Test", lastName = "User", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return id;
        }

        private async Task<Guid> CreateListing(Guid seller)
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
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
    }
}
