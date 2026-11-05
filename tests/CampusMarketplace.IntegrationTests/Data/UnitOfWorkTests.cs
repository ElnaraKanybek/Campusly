using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    // Each repository call saves on its own, so only a real transaction can make several of them all-or-nothing.
    [Collection(ApiCollection.Name)]
    public sealed class UnitOfWorkTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private Guid seller;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = await ListingDataSupport.AddUser(factory);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task InTransaction_WorkSucceeds_CommitsEveryWrite()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);

            await unitOfWork.InTransaction(async () =>
            {
                await listings.Add(ListingDataSupport.NewListing(seller, title: "First"));
                await listings.Add(ListingDataSupport.NewListing(seller, title: "Second"));
                return 0;
            });

            Assert.Equal(["First", "Second"], (await ReadTitles()).Order());
        }

        [Fact]
        public async Task InTransaction_ReturnsWhatTheWorkReturns()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);
            var listing = ListingDataSupport.NewListing(seller);

            var returned = await unitOfWork.InTransaction(async () =>
            {
                await listings.Add(listing);
                return listing.Id;
            });

            Assert.Equal(listing.Id, returned);
        }

        [Fact]
        public async Task InTransaction_WorkThrowsAfterAWrite_RollsBackAndRethrows()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.InTransaction<int>(async () =>
            {
                await listings.Add(ListingDataSupport.NewListing(seller, title: "Written then undone"));
                throw new InvalidOperationException("boom");
            }));

            Assert.Equal("boom", exception.Message);
            Assert.Empty(await ReadTitles());
        }

        [Fact]
        public async Task InTransaction_SecondWriteFailsAtTheDatabase_FirstWriteIsRolledBack()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);

            await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.InTransaction(async () =>
            {
                await listings.Add(ListingDataSupport.NewListing(seller, title: "Fine on its own"));
                await listings.Add(ListingDataSupport.NewListing(Guid.NewGuid(), title: "Unknown seller"));
                return 0;
            }));

            Assert.Empty(await ReadTitles());
        }

        [Fact]
        public async Task InTransaction_AcrossAreas_RollsBackListingAndAvailabilityTogether()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);
            var inventory = scope.ServiceProvider.GetRequiredService<IInventoryRepository>();
            var listing = ListingDataSupport.NewListing(seller);

            await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.InTransaction<int>(async () =>
            {
                await listings.Add(listing);
                await inventory.Add(new ItemAvailability { ListingId = listing.Id, SellerId = seller, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow }, null);
                throw new InvalidOperationException("later step failed");
            }));

            using var check = factory.Services.CreateScope();
            var context = check.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            Assert.Empty(await context.Listings.ToListAsync());
            Assert.Empty(await context.Availabilities.ToListAsync());
        }

        [Fact]
        public async Task InTransaction_AfterAFailure_NothingLeftoverIsSavedByALaterSave()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.InTransaction<int>(async () =>
            {
                context.Listings.Add(ListingDataSupport.NewListing(seller, title: "Tracked but never saved"));
                throw new InvalidOperationException("boom");
            }));
            await listings.Add(ListingDataSupport.NewListing(seller, title: "Saved afterwards"));

            Assert.DoesNotContain(context.ChangeTracker.Entries<Listing>(), entry => entry.State == EntityState.Added);
            Assert.Equal(["Saved afterwards"], await ReadTitles());
        }

        [Fact]
        public async Task InTransaction_CanBeUsedAgainAfterARollback()
        {
            using var scope = factory.Services.CreateScope();
            var (unitOfWork, listings) = Services(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.InTransaction<int>(() => throw new InvalidOperationException("first fails")));

            await unitOfWork.InTransaction(async () =>
            {
                await listings.Add(ListingDataSupport.NewListing(seller, title: "Second attempt"));
                return 0;
            });

            Assert.Equal(["Second attempt"], await ReadTitles());
        }

        private static (IUnitOfWork, IListingRepository) Services(IServiceScope scope)
        {
            return (scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), scope.ServiceProvider.GetRequiredService<IListingRepository>());
        }

        private async Task<List<string>> ReadTitles()
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            return await context.Listings.AsNoTracking().OrderBy(l => l.Title).Select(l => l.Title).ToListAsync();
        }
    }
}
