using CampusMarketplace.Api.Authorization;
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
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly Guid sellerId = Guid.NewGuid();
        private readonly ListingService service;

        public ListingServiceTests()
        {
            categoryService.GetById(ActiveCategoryId).Returns(new Category { Id = ActiveCategoryId, IsActive = true });
            categoryService.GetById(InactiveCategoryId).Returns(new Category { Id = InactiveCategoryId, IsActive = false });
            unitOfWork.InTransaction(Arg.Any<Func<Task<Listing>>>()).Returns(call => call.Arg<Func<Task<Listing>>>()());
            unitOfWork.InTransaction(Arg.Any<Func<Task<bool>>>()).Returns(call => call.Arg<Func<Task<bool>>>()());
            service = new ListingService(repository, categoryService, userService, inventoryService, unitOfWork, currentUser);
        }

        [Fact]
        public async Task Create_ValidRequest_AddsListingAndAvailability()
        {
            userService.RequireCurrent().Returns(new UserProfile { Id = sellerId, IsActive = true });

            var listing = await service.Create(new CreateListingRequest("  TI-84 Calculator  ", "Works", 40m, ItemCondition.Good, ActiveCategoryId, " North "));

            Assert.Equal("TI-84 Calculator", listing.Title);
            Assert.Equal("North", listing.Campus);
            Assert.Equal(sellerId, listing.SellerId);
            await repository.Received(1).Add(listing);
            await inventoryService.Received(1).CreateForListing(listing.Id, sellerId);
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
        public async Task Create_CallerHasNoProfile_ThrowsNotFoundAndWritesNothing()
        {
            userService.RequireCurrent().ThrowsAsync(new NotFoundException("You don't have a profile yet. Create one with POST /api/users first."));
            var request = new CreateListingRequest("Desk lamp", "", 10m, ItemCondition.Fair, ActiveCategoryId, "North");

            var exception = await Assert.ThrowsAsync<NotFoundException>(() => service.Create(request));

            Assert.Contains("profile", exception.Message);
            await repository.DidNotReceive().Add(Arg.Any<Listing>());
            await inventoryService.DidNotReceive().CreateForListing(Arg.Any<Guid>(), Arg.Any<Guid>());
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

        [Fact]
        public async Task Create_SellerIsTheCallersOwnProfile_NotAnythingFromTheRequest()
        {
            userService.RequireCurrent().Returns(new UserProfile { Id = sellerId, IsActive = true });

            var listing = await service.Create(new CreateListingRequest("Desk lamp", "Bright", 10m, ItemCondition.Fair, ActiveCategoryId, "North"));

            Assert.Equal(sellerId, listing.SellerId);
            await userService.Received(1).RequireCurrent();
            await inventoryService.Received(1).CreateForListing(listing.Id, sellerId);
        }

        [Fact]
        public async Task Create_WritesTheListingAndItsAvailabilityInsideOneTransaction()
        {
            userService.RequireCurrent().Returns(new UserProfile { Id = sellerId, IsActive = true });

            await service.Create(new CreateListingRequest("Desk lamp", "Bright", 10m, ItemCondition.Fair, ActiveCategoryId, "North"));

            await unitOfWork.Received(1).InTransaction(Arg.Any<Func<Task<Listing>>>());
            await repository.Received(1).Add(Arg.Any<Listing>());
            await inventoryService.Received(1).CreateForListing(Arg.Any<Guid>(), sellerId);
        }

        [Fact]
        public async Task Create_AvailabilityFails_TheErrorReachesTheCallerSoTheTransactionRollsBack()
        {
            userService.RequireCurrent().Returns(new UserProfile { Id = sellerId, IsActive = true });
            inventoryService.CreateForListing(Arg.Any<Guid>(), Arg.Any<Guid>()).ThrowsAsync(new ConflictException("Availability already exists."));

            await Assert.ThrowsAsync<ConflictException>(() =>
                service.Create(new CreateListingRequest("Desk lamp", "Bright", 10m, ItemCondition.Fair, ActiveCategoryId, "North")));
        }

        [Fact]
        public async Task Create_UnknownCategory_Throws()
        {
            categoryService.GetById(999).Returns((Category?)null);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.Create(new CreateListingRequest("Desk lamp", "", 10m, ItemCondition.Fair, 999, "North")));

            Assert.Contains("does not exist", exception.Message);
            await repository.DidNotReceive().Add(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Update_ByANonSeller_ThrowsForbiddenAndChangesNothing()
        {
            var listing = ExistingListing();
            currentUser.UserId.Returns(Guid.NewGuid());

            var exception = await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(listing.Id, UpdateRequest("Hijacked")));

            Assert.Equal("Only the seller can change this listing.", exception.Message);
            Assert.Equal("Old title", listing.Title);
            await repository.DidNotReceive().Update(Arg.Any<Listing>());
        }

        [Fact]
        public async Task Update_ByANonSellerOnASoldListing_IsForbiddenNotConflict()
        {
            var listing = ExistingListing();
            inventoryService.GetById(listing.Id).Returns(new ItemAvailability { ListingId = listing.Id, Status = AvailabilityStatus.Sold });
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(listing.Id, UpdateRequest("Hijacked")));
            await inventoryService.DidNotReceive().GetById(Arg.Any<Guid>());
        }

        [Fact]
        public async Task Update_CallerWithNoIdentity_ThrowsForbidden()
        {
            var listing = ExistingListing();
            currentUser.UserId.Returns(Guid.Empty);

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Update(listing.Id, UpdateRequest("Anonymous edit")));
        }

        [Fact]
        public async Task Update_UnknownListing_IsNotFoundForEveryoneSoItNeverLeaksOwnership()
        {
            currentUser.UserId.Returns(Guid.NewGuid());

            Assert.Null(await service.Update(Guid.NewGuid(), UpdateRequest("Anything")));
        }

        [Fact]
        public async Task Update_SameCategory_DoesNotLookTheCategoryUp()
        {
            var listing = ExistingListing();
            categoryService.ClearReceivedCalls();

            await service.Update(listing.Id, UpdateRequest("New title"));

            await categoryService.DidNotReceive().GetById(Arg.Any<int>());
        }

        [Fact]
        public async Task Update_MovingToAnActiveCategory_Succeeds()
        {
            var listing = ExistingListing();
            categoryService.GetById(5).Returns(new Category { Id = 5, IsActive = true });

            var updated = await service.Update(listing.Id, UpdateRequest("New title") with { CategoryId = 5 });

            Assert.Equal(5, updated!.CategoryId);
        }

        [Fact]
        public async Task Update_KeepsTheSellerAndTheCreationTime()
        {
            var listing = ExistingListing();
            var createdAt = listing.CreatedAt;

            var updated = await service.Update(listing.Id, UpdateRequest("New title"));

            Assert.Equal(sellerId, updated!.SellerId);
            Assert.Equal(createdAt, updated.CreatedAt);
            Assert.True(updated.UpdatedAt >= DateTime.UtcNow.AddMinutes(-1));
        }

        [Fact]
        public async Task Delete_ByANonSeller_ThrowsForbiddenAndDeletesNothing()
        {
            var listing = ExistingListing();
            currentUser.UserId.Returns(Guid.NewGuid());

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(listing.Id));

            Assert.False(listing.IsDeleted);
            await repository.DidNotReceive().Update(Arg.Any<Listing>());
            await inventoryService.DidNotReceive().Delete(Arg.Any<Guid>());
        }

        [Fact]
        public async Task Delete_CallerWithNoIdentity_ThrowsForbidden()
        {
            var listing = ExistingListing();
            currentUser.UserId.Returns(Guid.Empty);

            await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(listing.Id));
        }

        [Fact]
        public async Task Delete_SellerOfASoldListing_StillSoftDeletes()
        {
            var listing = ExistingListing();
            inventoryService.GetById(listing.Id).Returns(new ItemAvailability { ListingId = listing.Id, Status = AvailabilityStatus.Sold });

            var deleted = await service.Delete(listing.Id);

            Assert.True(deleted);
            Assert.True(listing.IsDeleted);
        }

        [Fact]
        public async Task Delete_RunsInsideATransactionWithTheAvailabilityRemoval()
        {
            var listing = ExistingListing();

            await service.Delete(listing.Id);

            await unitOfWork.Received(1).InTransaction(Arg.Any<Func<Task<bool>>>());
            await repository.Received(1).Update(listing);
            await inventoryService.Received(1).Delete(listing.Id);
        }

        [Fact]
        public async Task Delete_AvailabilityRemovalFails_TheErrorReachesTheCallerSoTheTransactionRollsBack()
        {
            var listing = ExistingListing();
            inventoryService.Delete(listing.Id).ThrowsAsync(new InvalidOperationException("could not remove"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Delete(listing.Id));
        }

        [Fact]
        public async Task GetById_Unknown_ReturnsNull()
        {
            Assert.Null(await service.GetById(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetAll_PassesTheFiltersStraightToTheRepository()
        {
            var seller = Guid.NewGuid();
            repository.GetAll(seller, 3, "North").Returns([new Listing { Title = "Match" }]);

            var result = await service.GetAll(seller, 3, "North");

            Assert.Equal("Match", Assert.Single(result).Title);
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
            currentUser.UserId.Returns(sellerId);
            return listing;
        }

        private static UpdateListingRequest UpdateRequest(string title)
        {
            return new UpdateListingRequest(title, "Updated", 12m, ItemCondition.Good, ActiveCategoryId, "North");
        }
    }
}
