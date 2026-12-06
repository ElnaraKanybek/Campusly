using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Api.Services;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CampusMarketplace.Listings.UnitTests.Services
{
    public class InventoryServiceTests
    {
        private readonly IInventoryRepository repository = Substitute.For<IInventoryRepository>();
        private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        private readonly InventoryService service;
        private readonly Guid sellerId = Guid.NewGuid();
        private readonly Guid buyerId = Guid.NewGuid();

        public InventoryServiceTests()
        {
            service = new InventoryService(repository, currentUser);
        }

        [Fact]
        public async Task Reserve_Available_ReservesForBuyerAndRecordsHistory()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(buyerId);
            var result = await service.Reserve(item.ListingId, new ReserveRequest(24));

            Assert.NotNull(result);
            Assert.Equal(AvailabilityStatus.Reserved, result.Status);
            Assert.Equal(buyerId, result.ReservedByUserId);
            Assert.InRange(result.ReservedUntil!.Value, DateTime.UtcNow.AddHours(23), DateTime.UtcNow.AddHours(25));
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h =>
                h.Count == 1 && h[0].FromStatus == AvailabilityStatus.Available && h[0].ToStatus == AvailabilityStatus.Reserved && h[0].ChangedByUserId == buyerId));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(73)]
        public async Task Reserve_HoldHoursOutOfRange_Throws(int holdHours)
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(buyerId);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reserve(item.ListingId, new ReserveRequest(holdHours)));
        }

        [Fact]
        public async Task Reserve_AlreadyReserved_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: Guid.NewGuid(), reservedUntil: DateTime.UtcNow.AddHours(1));

            ActAs(buyerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Reserve(item.ListingId, new ReserveRequest()));
        }

        [Fact]
        public async Task Reserve_Sold_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Sold);

            ActAs(buyerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Reserve(item.ListingId, new ReserveRequest()));
        }

        [Fact]
        public async Task Reserve_BySeller_Throws()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(sellerId);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reserve(item.ListingId, new ReserveRequest()));
        }

        [Fact]
        public async Task Reserve_ExpiredReservation_ExpiresThenReserves()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: Guid.NewGuid(), reservedUntil: DateTime.UtcNow.AddMinutes(-1));

            ActAs(buyerId);
            var result = await service.Reserve(item.ListingId, new ReserveRequest());

            Assert.Equal(buyerId, result!.ReservedByUserId);
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h =>
                h.Count == 2
                && h[0].ToStatus == AvailabilityStatus.Available && h[0].ChangedByUserId == null
                && h[1].ToStatus == AvailabilityStatus.Reserved && h[1].ChangedByUserId == buyerId));
        }

        [Fact]
        public async Task Reserve_MissingListing_ReturnsNull()
        {
            ActAs(buyerId);
            Assert.Null(await service.Reserve(Guid.NewGuid(), new ReserveRequest()));
        }

        [Fact]
        public async Task Reserve_ConcurrentChange_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Available);
            repository.Update(item, Arg.Any<List<AvailabilityHistory>>()).ThrowsAsync(new DbUpdateConcurrencyException("changed"));

            ActAs(buyerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Reserve(item.ListingId, new ReserveRequest()));
        }

        [Fact]
        public async Task Release_ByReservingBuyer_MakesAvailable()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));

            ActAs(buyerId);
            var result = await service.Release(item.ListingId);

            Assert.Equal(AvailabilityStatus.Available, result!.Status);
            Assert.Null(result.ReservedByUserId);
            Assert.Null(result.ReservedUntil);
        }

        [Fact]
        public async Task Release_ByStranger_ThrowsForbidden()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));

            ActAs(Guid.NewGuid());
            await Assert.ThrowsAsync<ForbiddenException>(() => service.Release(item.ListingId));
        }

        [Fact]
        public async Task Release_NotReserved_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(sellerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Release(item.ListingId));
        }

        [Fact]
        public async Task Sell_FromReserved_KeepsBuyerAsRecord()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));

            ActAs(sellerId);
            var result = await service.Sell(item.ListingId);

            Assert.Equal(AvailabilityStatus.Sold, result!.Status);
            Assert.Equal(buyerId, result.ReservedByUserId);
            Assert.Null(result.ReservedUntil);
        }

        [Fact]
        public async Task Sell_ByNonSeller_ThrowsForbidden()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(buyerId);
            await Assert.ThrowsAsync<ForbiddenException>(() => service.Sell(item.ListingId));
        }

        [Fact]
        public async Task Sell_AlreadySold_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Sold);

            ActAs(sellerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Sell(item.ListingId));
        }

        [Fact]
        public async Task Create_ExistingRow_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(sellerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Create(new CreateAvailabilityRequest(item.ListingId)));
        }

        [Fact]
        public async Task GetBatch_OverLimit_Throws()
        {
            var ids = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToList();

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetBatch(new BatchAvailabilityRequest(ids)));
        }

        [Fact]
        public async Task GetBatch_EmptyList_Throws()
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetBatch(new BatchAvailabilityRequest([])));

            Assert.Equal("ListingIds must contain at least one id.", exception.Message);
            await repository.DidNotReceive().GetByIds(Arg.Any<List<Guid>>());
        }

        [Fact]
        public async Task GetBatch_Null_Throws()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetBatch(new BatchAvailabilityRequest(null!)));
        }

        [Fact]
        public async Task GetBatch_ExactlyAtLimit_IsAllowed()
        {
            var ids = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
            repository.GetByIds(Arg.Any<List<Guid>>()).Returns([]);

            await service.GetBatch(new BatchAvailabilityRequest(ids));

            await repository.Received(1).GetByIds(Arg.Is<List<Guid>>(list => list.Count == 100));
        }

        [Fact]
        public async Task GetBatch_ExpiredHold_IsReleasedAndRecordedBeforeReturning()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddMinutes(-1));
            repository.GetByIds(Arg.Any<List<Guid>>()).Returns([item]);

            var result = await service.GetBatch(new BatchAvailabilityRequest([item.ListingId]));

            Assert.Equal(AvailabilityStatus.Available, result.Single().Status);
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h => h.Count == 1 && h[0].ToStatus == AvailabilityStatus.Available && h[0].ChangedByUserId == null));
        }

        [Fact]
        public async Task GetById_ExpiredHold_IsReleasedAndRecordedBeforeReturning()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddMinutes(-1));

            var result = await service.GetById(item.ListingId);

            Assert.Equal(AvailabilityStatus.Available, result!.Status);
            Assert.Null(result.ReservedByUserId);
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h => h.Count == 1 && h[0].ToStatus == AvailabilityStatus.Available));
        }

        [Fact]
        public async Task GetById_ActiveHold_IsLeftAlone()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));

            var result = await service.GetById(item.ListingId);

            Assert.Equal(AvailabilityStatus.Reserved, result!.Status);
            await repository.DidNotReceive().Update(Arg.Any<ItemAvailability>(), Arg.Any<List<AvailabilityHistory>>());
        }

        [Fact]
        public async Task History_ExpiredHold_IsReleasedAndRecordedBeforeReading()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddMinutes(-1));
            repository.GetHistory(item.ListingId).Returns([]);

            await service.History(item.ListingId);

            Received.InOrder(() =>
            {
                repository.Update(item, Arg.Any<List<AvailabilityHistory>>());
                repository.GetHistory(item.ListingId);
            });
        }

        [Fact]
        public async Task History_MissingListing_ReturnsNull()
        {
            Assert.Null(await service.History(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetById_ExpiryLosesRace_ReturnsTheOtherRequestsVersion()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddMinutes(-1));
            repository.Update(item, Arg.Any<List<AvailabilityHistory>>()).ThrowsAsync(new DbUpdateConcurrencyException("changed"));

            var result = await service.GetById(item.ListingId);

            Assert.NotNull(result);
            await repository.Received(1).Reload(item);
        }

        [Fact]
        public async Task GetBatch_DuplicateIds_QueriesDistinct()
        {
            var id = Guid.NewGuid();
            repository.GetByIds(Arg.Any<List<Guid>>()).Returns([]);

            await service.GetBatch(new BatchAvailabilityRequest([id, id]));

            await repository.Received(1).GetByIds(Arg.Is<List<Guid>>(ids => ids.Count == 1 && ids[0] == id));
        }

        [Fact]
        public async Task Create_NewListing_SetsSellerFromCaller()
        {
            var listingId = Guid.NewGuid();
            ActAs(sellerId);

            var item = await service.Create(new CreateAvailabilityRequest(listingId));

            Assert.Equal(sellerId, item.SellerId);
            Assert.Equal(AvailabilityStatus.Available, item.Status);
        }

        [Fact]
        public async Task CreateForListing_ExplicitSeller_IgnoresCaller()
        {
            var listingId = Guid.NewGuid();
            ActAs(Guid.NewGuid());

            var item = await service.CreateForListing(listingId, sellerId);

            Assert.Equal(sellerId, item.SellerId);
            Assert.Equal(listingId, item.ListingId);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(72)]
        public async Task Reserve_HoldHoursAtTheLimits_Succeeds(int holdHours)
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(buyerId);
            var result = await service.Reserve(item.ListingId, new ReserveRequest(holdHours));

            Assert.Equal(AvailabilityStatus.Reserved, result!.Status);
            Assert.InRange(result.ReservedUntil!.Value, DateTime.UtcNow.AddHours(holdHours).AddMinutes(-1), DateTime.UtcNow.AddHours(holdHours).AddMinutes(1));
        }

        [Fact]
        public async Task Reserve_HoldHoursOutOfRange_NeverReadsOrWritesTheItem()
        {
            ActAs(buyerId);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reserve(Guid.NewGuid(), new ReserveRequest(0)));

            await repository.DidNotReceive().GetById(Arg.Any<Guid>());
            await repository.DidNotReceive().Update(Arg.Any<ItemAvailability>(), Arg.Any<List<AvailabilityHistory>>());
        }

        [Fact]
        public async Task Reserve_CallerWithNoIdentity_Throws()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(Guid.Empty);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reserve(item.ListingId, new ReserveRequest()));

            await repository.DidNotReceive().Update(Arg.Any<ItemAvailability>(), Arg.Any<List<AvailabilityHistory>>());
        }

        [Fact]
        public async Task Reserve_BySeller_WritesNothing()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(sellerId);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.Reserve(item.ListingId, new ReserveRequest()));

            await repository.DidNotReceive().Update(Arg.Any<ItemAvailability>(), Arg.Any<List<AvailabilityHistory>>());
            Assert.Equal(AvailabilityStatus.Available, item.Status);
        }

        [Fact]
        public async Task Reserve_TakesTheBuyerFromTheCurrentUserOnly()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            var item = Existing(AvailabilityStatus.Available);

            ActAs(first);
            await service.Reserve(item.ListingId, new ReserveRequest());
            ActAs(second);

            Assert.Equal(first, item.ReservedByUserId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Reserve(item.ListingId, new ReserveRequest()));
            Assert.Equal(first, item.ReservedByUserId);
        }

        [Fact]
        public async Task Release_BySeller_MakesAvailable()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(2));

            ActAs(sellerId);
            var result = await service.Release(item.ListingId);

            Assert.Equal(AvailabilityStatus.Available, result!.Status);
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h => h.Count == 1 && h[0].ChangedByUserId == sellerId));
        }

        [Fact]
        public async Task Release_ConcurrentChange_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));
            repository.Update(item, Arg.Any<List<AvailabilityHistory>>()).ThrowsAsync(new DbUpdateConcurrencyException("changed"));

            ActAs(buyerId);
            var exception = await Assert.ThrowsAsync<ConflictException>(() => service.Release(item.ListingId));

            Assert.Equal("The item was changed by another request. Please retry.", exception.Message);
        }

        [Fact]
        public async Task Release_MissingListing_ReturnsNull()
        {
            ActAs(buyerId);
            Assert.Null(await service.Release(Guid.NewGuid()));
        }

        [Fact]
        public async Task Sell_FromAvailable_MarksSoldAndRecordsHistory()
        {
            var item = Existing(AvailabilityStatus.Available);

            ActAs(sellerId);
            var result = await service.Sell(item.ListingId);

            Assert.Equal(AvailabilityStatus.Sold, result!.Status);
            await repository.Received(1).Update(item, Arg.Is<List<AvailabilityHistory>>(h =>
                h.Count == 1 && h[0].FromStatus == AvailabilityStatus.Available && h[0].ToStatus == AvailabilityStatus.Sold && h[0].ChangedByUserId == sellerId));
        }

        [Fact]
        public async Task Sell_ByNonSeller_WritesNothing()
        {
            var item = Existing(AvailabilityStatus.Reserved, reservedBy: buyerId, reservedUntil: DateTime.UtcNow.AddHours(1));

            ActAs(buyerId);
            await Assert.ThrowsAsync<ForbiddenException>(() => service.Sell(item.ListingId));

            await repository.DidNotReceive().Update(Arg.Any<ItemAvailability>(), Arg.Any<List<AvailabilityHistory>>());
            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
        }

        [Fact]
        public async Task Sell_ConcurrentChange_ThrowsConflict()
        {
            var item = Existing(AvailabilityStatus.Available);
            repository.Update(item, Arg.Any<List<AvailabilityHistory>>()).ThrowsAsync(new DbUpdateConcurrencyException("changed"));

            ActAs(sellerId);
            await Assert.ThrowsAsync<ConflictException>(() => service.Sell(item.ListingId));
        }

        [Fact]
        public async Task Sell_MissingListing_ReturnsNull()
        {
            ActAs(sellerId);
            Assert.Null(await service.Sell(Guid.NewGuid()));
        }

        [Fact]
        public async Task Delete_ExistingRow_DeletesItAndReturnsTrue()
        {
            var item = Existing(AvailabilityStatus.Available);

            var deleted = await service.Delete(item.ListingId);

            Assert.True(deleted);
            await repository.Received(1).Delete(item);
        }

        [Fact]
        public async Task Delete_MissingRow_ReturnsFalse()
        {
            var deleted = await service.Delete(Guid.NewGuid());

            Assert.False(deleted);
            await repository.DidNotReceive().Delete(Arg.Any<ItemAvailability>());
        }

        [Fact]
        public async Task Create_EmptyListingId_Throws()
        {
            ActAs(sellerId);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.Create(new CreateAvailabilityRequest(Guid.Empty)));

            Assert.Equal("ListingId is required.", exception.Message);
            await repository.DidNotReceive().Add(Arg.Any<ItemAvailability>(), Arg.Any<AvailabilityHistory?>());
        }

        [Fact]
        public async Task GetById_MissingListing_ReturnsNull()
        {
            Assert.Null(await service.GetById(Guid.NewGuid()));
        }

        private void ActAs(Guid userId)
        {
            currentUser.UserId.Returns(userId);
        }

        private ItemAvailability Existing(AvailabilityStatus status, Guid? reservedBy = null, DateTime? reservedUntil = null)
        {
            var item = new ItemAvailability
            {
                ListingId = Guid.NewGuid(),
                Status = status,
                SellerId = sellerId,
                ReservedByUserId = reservedBy,
                ReservedUntil = reservedUntil
            };
            repository.GetById(item.ListingId).Returns(item);
            return item;
        }
    }
}
