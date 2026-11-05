using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    // ListingRepository against the real database, because filters, soft delete, precision and foreign keys are SQL behaviour.
    [Collection(ApiCollection.Name)]
    public sealed class ListingRepositoryTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private Guid seller;
        private Guid otherSeller;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = await ListingDataSupport.AddUser(factory);
            otherSeller = await ListingDataSupport.AddUser(factory);
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task GetAll_NoFilters_ReturnsEveryLiveListingNewestFirst()
        {
            var now = DateTime.UtcNow;
            var oldest = ListingDataSupport.NewListing(seller, title: "Oldest", createdAt: now.AddHours(-3));
            var newest = ListingDataSupport.NewListing(otherSeller, title: "Newest", createdAt: now);
            var middle = ListingDataSupport.NewListing(seller, title: "Middle", createdAt: now.AddHours(-1));
            await Add(oldest, newest, middle);

            var result = await Run(repository => repository.GetAll(null, null, null));

            Assert.Equal(["Newest", "Middle", "Oldest"], result.Select(l => l.Title));
        }

        [Fact]
        public async Task GetAll_BySeller_ReturnsOnlyThatSellersListings()
        {
            await Add(ListingDataSupport.NewListing(seller), ListingDataSupport.NewListing(seller), ListingDataSupport.NewListing(otherSeller));

            var result = await Run(repository => repository.GetAll(seller, null, null));

            Assert.Equal(2, result.Count);
            Assert.All(result, listing => Assert.Equal(seller, listing.SellerId));
        }

        [Fact]
        public async Task GetAll_ByCategory_ReturnsOnlyThatCategory()
        {
            await Add(ListingDataSupport.NewListing(seller, categoryId: 1), ListingDataSupport.NewListing(seller, categoryId: 2), ListingDataSupport.NewListing(seller, categoryId: 2));

            var result = await Run(repository => repository.GetAll(null, 2, null));

            Assert.Equal(2, result.Count);
            Assert.All(result, listing => Assert.Equal(2, listing.CategoryId));
        }

        [Fact]
        public async Task GetAll_ByCampus_MatchesTheTrimmedCampus()
        {
            await Add(ListingDataSupport.NewListing(seller, campus: "Downtown"), ListingDataSupport.NewListing(seller, campus: "North"));

            var result = await Run(repository => repository.GetAll(null, null, "  Downtown  "));

            Assert.Equal("Downtown", Assert.Single(result).Campus);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task GetAll_BlankCampus_IsIgnored(string campus)
        {
            await Add(ListingDataSupport.NewListing(seller, campus: "Downtown"), ListingDataSupport.NewListing(seller, campus: "North"));

            var result = await Run(repository => repository.GetAll(null, null, campus));

            Assert.Equal(2, result.Count);
        }

        [Fact]
        public async Task GetAll_AllThreeFilters_AreCombinedWithAnd()
        {
            var match = ListingDataSupport.NewListing(seller, categoryId: 2, campus: "North");
            await Add(match, ListingDataSupport.NewListing(seller, categoryId: 2, campus: "Downtown"), ListingDataSupport.NewListing(seller, categoryId: 3, campus: "North"), ListingDataSupport.NewListing(otherSeller, categoryId: 2, campus: "North"));

            var result = await Run(repository => repository.GetAll(seller, 2, "North"));

            Assert.Equal(match.Id, Assert.Single(result).Id);
        }

        [Fact]
        public async Task GetAll_NothingMatches_ReturnsAnEmptyList()
        {
            await Add(ListingDataSupport.NewListing(seller));

            Assert.Empty(await Run(repository => repository.GetAll(Guid.NewGuid(), null, null)));
        }

        [Fact]
        public async Task GetAll_ReturnsUntrackedEntities()
        {
            await Add(ListingDataSupport.NewListing(seller));
            using var scope = factory.Services.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IListingRepository>();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            var result = await repository.GetAll(null, null, null);

            Assert.Single(result);
            Assert.Empty(context.ChangeTracker.Entries<Listing>());
        }

        [Fact]
        public async Task SoftDeletedListing_NeverAppearsInReads()
        {
            var live = ListingDataSupport.NewListing(seller, title: "Live");
            var deleted = ListingDataSupport.NewListing(seller, title: "Deleted");
            await Add(live, deleted);
            await Run(async repository =>
            {
                var loaded = (await repository.GetById(deleted.Id))!;
                loaded.IsDeleted = true;
                await repository.Update(loaded);
                return 0;
            });

            var all = await Run(repository => repository.GetAll(null, null, null));
            var bySeller = await Run(repository => repository.GetAll(seller, null, null));
            var byId = await Run(repository => repository.GetById(deleted.Id));

            Assert.Equal("Live", Assert.Single(all).Title);
            Assert.Equal("Live", Assert.Single(bySeller).Title);
            Assert.Null(byId);
        }

        [Fact]
        public async Task SoftDeletedListing_IsStillInTheTable()
        {
            var listing = ListingDataSupport.NewListing(seller);
            await Add(listing);
            await Run(async repository =>
            {
                var loaded = (await repository.GetById(listing.Id))!;
                loaded.IsDeleted = true;
                await repository.Update(loaded);
                return 0;
            });
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            var row = await context.Listings.IgnoreQueryFilters().SingleAsync(l => l.Id == listing.Id);

            Assert.True(row.IsDeleted);
        }

        [Fact]
        public async Task GetById_ReturnsATrackedEntityThatUpdateCanSave()
        {
            var listing = ListingDataSupport.NewListing(seller, title: "Before");
            await Add(listing);

            await Run(async repository =>
            {
                var loaded = (await repository.GetById(listing.Id))!;
                loaded.Title = "After";
                loaded.Price = 45.50m;
                await repository.Update(loaded);
                return 0;
            });

            var reloaded = (await Run(repository => repository.GetById(listing.Id)))!;
            Assert.Equal("After", reloaded.Title);
            Assert.Equal(45.50m, reloaded.Price);
        }

        [Fact]
        public async Task GetById_UnknownId_ReturnsNull()
        {
            Assert.Null(await Run(repository => repository.GetById(Guid.NewGuid())));
        }

        [Fact]
        public async Task Price_IsStoredWithTwoDecimalsAndFitsTenDigits()
        {
            var cheap = ListingDataSupport.NewListing(seller, price: 12.34m);
            var huge = ListingDataSupport.NewListing(seller, price: 99999999.99m);
            await Add(cheap, huge);

            var result = await Run(repository => repository.GetAll(null, null, null));

            Assert.Equal(12.34m, result.Single(l => l.Id == cheap.Id).Price);
            Assert.Equal(99999999.99m, result.Single(l => l.Id == huge.Id).Price);
        }

        [Fact]
        public async Task Condition_IsPersistedAsItsName()
        {
            await Add(ListingDataSupport.NewListing(seller));
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            var stored = await context.Database.SqlQueryRaw<string>("SELECT Condition AS Value FROM Listings").SingleAsync();

            Assert.Equal("Good", stored);
        }

        [Fact]
        public async Task Add_UnknownSeller_ViolatesTheForeignKey()
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Add(ListingDataSupport.NewListing(Guid.NewGuid())));
        }

        [Fact]
        public async Task Add_UnknownCategory_ViolatesTheForeignKey()
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Add(ListingDataSupport.NewListing(seller, categoryId: 9999)));
        }

        [Fact]
        public async Task DeletingACategoryThatHasListings_IsRestricted()
        {
            await Add(ListingDataSupport.NewListing(seller, categoryId: 3));
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            var category = await context.Categories.SingleAsync(c => c.Id == 3);
            context.Categories.Remove(category);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        [Fact]
        public async Task DeletingAUserThatHasListings_IsRestricted()
        {
            await Add(ListingDataSupport.NewListing(seller));
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            context.Users.Remove(await context.Users.SingleAsync(u => u.Id == seller));

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        private async Task Add(params Listing[] listings)
        {
            using var scope = factory.Services.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IListingRepository>();
            foreach (var listing in listings)
            {
                await repository.Add(listing);
            }
        }

        private async Task<T> Run<T>(Func<IListingRepository, Task<T>> action)
        {
            using var scope = factory.Services.CreateScope();
            return await action(scope.ServiceProvider.GetRequiredService<IListingRepository>());
        }
    }
}
