using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.Domain.Exceptions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CampusMarketplace.UnitTests.Services
{
    public class ListingServiceTests
    {
        private const int ActiveCategoryId = 1;
        private const int InactiveCategoryId = 2;

        private readonly IListingRepository repository = Substitute.For<IListingRepository>();
        private readonly ICategoryService categoryService = Substitute.For<ICategoryService>();
        private readonly IUserService userService = Substitute.For<IUserService>();
        private readonly IInventoryService inventoryService = Substitute.For<IInventoryService>();
        private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        private readonly ListingService service;
        private readonly Guid sellerId = Guid.NewGuid();

        public ListingServiceTests()
        {
            categoryService.GetById(ActiveCategoryId).Returns(new Category { Id = ActiveCategoryId, IsActive = true });
            categoryService.GetById(InactiveCategoryId).Returns(new Category { Id = InactiveCategoryId, IsActive = false });
            unitOfWork.InTransaction(Arg.Any<Func<Task<Listing>>>()).Returns(call => call.Arg<Func<Task<Listing>>>()());
            unitOfWork.InTransaction(Arg.Any<Func<Task<bool>>>()).Returns(call => call.Arg<Func<Task<bool>>>()());
            // The signed-in caller is the seller unless a test says otherwise.
            userService.RequireCurrent().Returns(new UserProfile { Id = sellerId, IsActive = true });
            service = new ListingService(repository, categoryService, userService, inventoryService, unitOfWork);
        }

        [Fact]
        public async Task Create_ValidRequest_AddsListingAndAvailability()
        {
            var listing = await service.Create(new CreateListingRequest("  TI-84 Calculator  ", "Works", 40m, ItemCondition.Good, ActiveCategoryId, " North "));

            Assert.Equal("TI-84 Calculator", listing.Title);
            Assert.Equal("North", listing.Campus);
            await repository.Received(1).Add(listing);
            await inventoryService.Received(1).Create(Arg.Is<CreateAvailabilityRequest>(r => r.ListingId == listing.Id && r.SellerId == sellerId));
        }

        [Theory]
        [InlineData("ab", 10, "North")]
        [InlineData("   ", 10, "North")]
        [InlineData("Valid title", -1, "North")]
        [InlineData("Valid title", 100001, "North")]
        [InlineData("Valid title", 10, "")]
        public async Task Create_InvalidInput_Throws(string title, decimal price, string campus)
        {
            var request = new CreateListingRequest(title, "", price, ItemCondition.Good, ActiveCategoryId, campus);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(request));
            await repository.DidNotReceive().Add(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Create_InactiveCategory_Throws()
        {
            var request = new CreateListingRequest("Desk lamp", "", 10m, ItemCondition.Fair, InactiveCategoryId, "North");

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(request));
            Assert.Contains("inactive", exception.Message);
        }

        [Fact]
        public async Task Create_CallerWithoutProfile_ThrowsForbiddenAndAddsNothing()
        {
            userService.RequireCurrent().ThrowsAsync(new ForbiddenException("No marketplace profile."));
            var request = new CreateListingRequest("Desk lamp", "", 10m, ItemCondition.Fair, ActiveCategoryId, "North");

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Create(request));
            await repository.DidNotReceive().Add(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Create_ValidRequest_UsesCallerAsSeller()
        {
            var listing = await service.Create(new CreateListingRequest("Desk lamp", "", 10m, ItemCondition.Fair, ActiveCategoryId, "North"));

            Assert.Equal(sellerId, listing.SellerId);
        }

        [Fact]
        public async Task Update_ByNonSeller_ThrowsForbiddenAndLeavesListingUnchanged()
        {
            var listing = ExistingListing();
            userService.RequireCurrent().Returns(new UserProfile { Id = Guid.NewGuid(), IsActive = true });

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(listing.Id, UpdateRequest("New title")));

            Assert.Equal("Old title", listing.Title);
            await repository.DidNotReceive().Update(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Delete_ByNonSeller_ThrowsForbiddenAndKeepsListing()
        {
            var listing = ExistingListing();
            userService.RequireCurrent().Returns(new UserProfile { Id = Guid.NewGuid(), IsActive = true });

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(listing.Id));

            Assert.False(listing.IsDeleted);
            await inventoryService.DidNotReceive().Delete(Arg.Any<Guid>());
        }

        [Theory]
        [InlineData(AvailabilityStatus.Available)]
        [InlineData(AvailabilityStatus.Reserved)]
        public async Task Update_NotSold_UpdatesListing(AvailabilityStatus status)
        {
            var listing = ExistingListing();
            inventoryService.GetById(listing.Id).Returns(new ItemAvailability { ListingId = listing.Id, Status = status });

            var updated = await service.Update(listing.Id, UpdateRequest("New title"));

            Assert.NotNull(updated);
            Assert.Equal("New title", updated.Title);
            await repository.Received(1).Update(listing);
        }

        [Fact]
        public async Task Update_SoldListing_ThrowsConflictAndLeavesListingUnchanged()
        {
            var listing = ExistingListing();
            inventoryService.GetById(listing.Id).Returns(new ItemAvailability { ListingId = listing.Id, Status = AvailabilityStatus.Sold });

            var exception = await Assert.ThrowsAsync<ConflictException>(() => service.Update(listing.Id, UpdateRequest("New title")));

            Assert.Equal("This listing has been sold and can no longer be edited.", exception.Message);
            Assert.Equal("Old title", listing.Title);
            await repository.DidNotReceive().Update(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Update_InvalidTitleOnSoldListing_ValidatesBeforeSoldCheck()
        {
            var listing = ExistingListing();
            inventoryService.GetById(listing.Id).Returns(new ItemAvailability { ListingId = listing.Id, Status = AvailabilityStatus.Sold });

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Update(listing.Id, UpdateRequest("ab")));
            await inventoryService.DidNotReceive().GetById(Arg.Any<Guid>());
        }

        [Fact]
        public async Task Update_MissingListing_ReturnsNull()
        {
            var updated = await service.Update(Guid.NewGuid(), UpdateRequest("New title"));

            Assert.Null(updated);
        }

        [Fact]
        public async Task Update_NoAvailabilityRow_StillUpdates()
        {
            var listing = ExistingListing();

            var updated = await service.Update(listing.Id, UpdateRequest("New title"));

            Assert.NotNull(updated);
        }

        [Fact]
        public async Task Update_ChangingToInactiveCategory_Throws()
        {
            var listing = ExistingListing();
            var request = UpdateRequest("New title") with { CategoryId = InactiveCategoryId };

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Update(listing.Id, request));
        }

        [Fact]
        public async Task Delete_ExistingListing_SoftDeletesAndDropsAvailability()
        {
            var listing = ExistingListing();

            var deleted = await service.Delete(listing.Id);

            Assert.True(deleted);
            Assert.True(listing.IsDeleted);
            await inventoryService.Received(1).Delete(listing.Id);
        }

        [Fact]
        public async Task Delete_MissingListing_ReturnsFalse()
        {
            Assert.False(await service.Delete(Guid.NewGuid()));
            await inventoryService.DidNotReceive().Delete(Arg.Any<Guid>());
        }

        private Listing ExistingListing()
        {
            var listing = new Listing
            {
                Id = Guid.NewGuid(),
                Title = "Old title",
                Price = 10m,
                Condition = ItemCondition.Good,
                CategoryId = ActiveCategoryId,
                SellerId = sellerId,
                Campus = "North"
            };
            repository.GetById(listing.Id).Returns(listing);
            return listing;
        }

        private static UpdateListingRequest UpdateRequest(string title)
        {
            return new UpdateListingRequest(title, "Updated", 12m, ItemCondition.Good, ActiveCategoryId, "North");
        }
    }
}
