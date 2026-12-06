using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.UnitTests.Domain
{
    public class AvailabilityRulesTests
    {
        private static readonly DateTime Now = new(2026, 10, 16, 12, 0, 0, DateTimeKind.Utc);
        private static readonly Guid SellerId = Guid.NewGuid();
        private static readonly Guid BuyerId = Guid.NewGuid();
        private static readonly Guid OtherId = Guid.NewGuid();

        [Fact]
        public void Reserve_AvailableItem_SetsHoldAndRecordsHistory()
        {
            var item = Item(AvailabilityStatus.Available);

            var history = AvailabilityRules.Reserve(item, BuyerId, 24, Now);

            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
            Assert.Equal(BuyerId, item.ReservedByUserId);
            Assert.Equal(Now.AddHours(24), item.ReservedUntil);
            var entry = Assert.Single(history);
            Assert.Equal(AvailabilityStatus.Available, entry.FromStatus);
            Assert.Equal(AvailabilityStatus.Reserved, entry.ToStatus);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(73)]
        public void ValidateReservation_HoldHoursOutOfRange_Throws(int holdHours)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => AvailabilityRules.ValidateReservation(BuyerId, holdHours));

            Assert.Equal("HoldHours must be between 1 and 72.", exception.Message);
        }

        [Fact]
        public void Reserve_BySeller_Throws()
        {
            var item = Item(AvailabilityStatus.Available);

            Assert.Throws<InvalidOperationException>(() => AvailabilityRules.Reserve(item, SellerId, 24, Now));
        }

        [Fact]
        public void Reserve_ExpiredHold_ReleasesThenReserves()
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedByUserId = Guid.NewGuid();
            item.ReservedUntil = Now.AddMinutes(-1);

            var history = AvailabilityRules.Reserve(item, BuyerId, 24, Now);

            Assert.Equal(2, history.Count);
            Assert.Equal(AvailabilityStatus.Available, history[0].ToStatus);
            Assert.Null(history[0].ChangedByUserId);
            Assert.Equal(BuyerId, item.ReservedByUserId);
        }

        [Fact]
        public void Release_ByUnrelatedUser_ThrowsForbidden()
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedByUserId = BuyerId;
            item.ReservedUntil = Now.AddHours(1);

            Assert.Throws<ForbiddenException>(() => AvailabilityRules.Release(item, Guid.NewGuid(), Now));
        }

        [Fact]
        public void Sell_ReservedItem_KeepsBuyerAndClearsHold()
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedByUserId = BuyerId;
            item.ReservedUntil = Now.AddHours(1);

            AvailabilityRules.Sell(item, SellerId, Now);

            Assert.Equal(AvailabilityStatus.Sold, item.Status);
            Assert.Equal(BuyerId, item.ReservedByUserId);
            Assert.Null(item.ReservedUntil);
        }

        [Fact]
        public void Sell_AlreadySold_ThrowsConflict()
        {
            var item = Item(AvailabilityStatus.Sold);

            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Sell(item, SellerId, Now));

            Assert.Equal("Item already sold.", exception.Message);
        }

        [Fact]
        public void ExpireReservation_HoldStillActive_ReturnsNull()
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedUntil = Now.AddMinutes(1);

            Assert.Null(AvailabilityRules.ExpireReservation(item, Now));
            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
        }

        // ----- Reserve: every starting state -----

        [Theory]
        [InlineData(1)]
        [InlineData(24)]
        [InlineData(72)]
        public void Reserve_HoldHoursWithinRange_HoldsUntilNowPlusHours(int holdHours)
        {
            var item = Item(AvailabilityStatus.Available);

            AvailabilityRules.Reserve(item, BuyerId, holdHours, Now);

            Assert.Equal(Now.AddHours(holdHours), item.ReservedUntil);
            Assert.Equal(Now, item.UpdatedAt);
        }

        [Fact]
        public void Reserve_RecordsWhoChangedItAndWhen()
        {
            var item = Item(AvailabilityStatus.Available);

            var entry = Assert.Single(AvailabilityRules.Reserve(item, BuyerId, 24, Now));

            Assert.Equal(item.ListingId, entry.ListingId);
            Assert.Equal(BuyerId, entry.ChangedByUserId);
            Assert.Equal(Now, entry.ChangedAt);
            Assert.NotEqual(Guid.Empty, entry.Id);
        }

        [Theory]
        [InlineData("buyer")]
        [InlineData("other")]
        public void Reserve_ActiveHold_ThrowsConflictAndChangesNothing(string who)
        {
            var item = Reserved(untilMinutesFromNow: 30);

            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Reserve(item, Actor(who), 24, Now));

            Assert.Equal("Item is already reserved.", exception.Message);
            Assert.Equal(BuyerId, item.ReservedByUserId);
            Assert.Equal(Now.AddMinutes(30), item.ReservedUntil);
        }

        [Fact]
        public void Reserve_HoldEndingExactlyNow_IsStillActive()
        {
            var item = Reserved(untilMinutesFromNow: 0);

            Assert.Throws<ConflictException>(() => AvailabilityRules.Reserve(item, Guid.NewGuid(), 24, Now));
        }

        [Fact]
        public void Reserve_Sold_ThrowsConflict()
        {
            var item = Item(AvailabilityStatus.Sold);

            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Reserve(item, BuyerId, 24, Now));

            Assert.Equal("Item already sold.", exception.Message);
        }

        [Fact]
        public void Reserve_BySeller_ThrowsWithTheRuleMessage()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => AvailabilityRules.Reserve(Item(AvailabilityStatus.Available), SellerId, 24, Now));

            Assert.Equal("Sellers cannot reserve their own item.", exception.Message);
        }

        [Fact]
        public void Reserve_EmptyBuyerId_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => AvailabilityRules.Reserve(Item(AvailabilityStatus.Available), Guid.Empty, 24, Now));

            Assert.Equal("BuyerId is required.", exception.Message);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(72)]
        public void ValidateReservation_HoldHoursAtTheLimits_IsAllowed(int holdHours)
        {
            AvailabilityRules.ValidateReservation(BuyerId, holdHours);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        public void ValidateReservation_ExtremeHoldHours_Throws(int holdHours)
        {
            Assert.Throws<InvalidOperationException>(() => AvailabilityRules.ValidateReservation(BuyerId, holdHours));
        }

        [Fact]
        public void Reserve_InvalidHoldHours_LeavesTheItemUntouched()
        {
            var item = Item(AvailabilityStatus.Available);

            Assert.Throws<InvalidOperationException>(() => AvailabilityRules.Reserve(item, BuyerId, 73, Now));

            Assert.Equal(AvailabilityStatus.Available, item.Status);
            Assert.Null(item.ReservedByUserId);
        }

        // ----- Release -----

        [Theory]
        [InlineData("buyer")]
        [InlineData("seller")]
        public void Release_ByTheBuyerOrTheSeller_MakesItAvailableAndRecordsWho(string who)
        {
            var item = Reserved(untilMinutesFromNow: 30);

            var entry = Assert.Single(AvailabilityRules.Release(item, Actor(who), Now));

            Assert.Equal(AvailabilityStatus.Available, item.Status);
            Assert.Null(item.ReservedByUserId);
            Assert.Null(item.ReservedUntil);
            Assert.Equal(Now, item.UpdatedAt);
            Assert.Equal(AvailabilityStatus.Reserved, entry.FromStatus);
            Assert.Equal(AvailabilityStatus.Available, entry.ToStatus);
            Assert.Equal(Actor(who), entry.ChangedByUserId);
        }

        [Theory]
        [InlineData("other")]
        [InlineData("empty")]
        public void Release_ByAnyoneElse_ThrowsForbiddenAndKeepsTheHold(string who)
        {
            var item = Reserved(untilMinutesFromNow: 30);

            var exception = Assert.Throws<ForbiddenException>(() => AvailabilityRules.Release(item, Actor(who), Now));

            Assert.Equal("Only the seller or the buyer who reserved the item can perform this action.", exception.Message);
            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
            Assert.Equal(BuyerId, item.ReservedByUserId);
        }

        [Fact]
        public void Release_AvailableItem_ThrowsConflict()
        {
            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Release(Item(AvailabilityStatus.Available), SellerId, Now));

            Assert.Equal("Item is not reserved.", exception.Message);
        }

        [Fact]
        public void Release_Sold_ThrowsConflict()
        {
            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Release(Item(AvailabilityStatus.Sold), SellerId, Now));

            Assert.Equal("Item already sold.", exception.Message);
        }

        [Fact]
        public void Release_AfterTheHoldLapsed_ThrowsBecauseItIsNoLongerReserved()
        {
            var item = Reserved(untilMinutesFromNow: -5);

            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Release(item, BuyerId, Now));

            Assert.Equal("Item is not reserved.", exception.Message);
        }

        // ----- Sell -----

        [Fact]
        public void Sell_AvailableItemBySeller_BecomesSoldWithNoBuyer()
        {
            var item = Item(AvailabilityStatus.Available);

            var entry = Assert.Single(AvailabilityRules.Sell(item, SellerId, Now));

            Assert.Equal(AvailabilityStatus.Sold, item.Status);
            Assert.Null(item.ReservedByUserId);
            Assert.Equal(Now, item.UpdatedAt);
            Assert.Equal(AvailabilityStatus.Available, entry.FromStatus);
            Assert.Equal(AvailabilityStatus.Sold, entry.ToStatus);
            Assert.Equal(SellerId, entry.ChangedByUserId);
        }

        [Fact]
        public void Sell_ReservedItemBySeller_RecordsTheReservedToSoldStep()
        {
            var item = Reserved(untilMinutesFromNow: 30);

            var entry = Assert.Single(AvailabilityRules.Sell(item, SellerId, Now));

            Assert.Equal(AvailabilityStatus.Reserved, entry.FromStatus);
            Assert.Equal(AvailabilityStatus.Sold, entry.ToStatus);
        }

        [Theory]
        [InlineData("buyer")]
        [InlineData("other")]
        [InlineData("empty")]
        public void Sell_ByANonSeller_ThrowsForbiddenAndChangesNothing(string who)
        {
            var item = Reserved(untilMinutesFromNow: 30);

            var exception = Assert.Throws<ForbiddenException>(() => AvailabilityRules.Sell(item, Actor(who), Now));

            Assert.Equal("Only the seller can perform this action.", exception.Message);
            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
        }

        [Fact]
        public void Sell_AfterTheHoldLapsed_RecordsTheExpiryThenTheSale()
        {
            var item = Reserved(untilMinutesFromNow: -5);

            var history = AvailabilityRules.Sell(item, SellerId, Now);

            Assert.Equal(AvailabilityStatus.Sold, item.Status);
            Assert.Null(item.ReservedByUserId);
            Assert.Equal(2, history.Count);
            Assert.Equal(AvailabilityStatus.Reserved, history[0].FromStatus);
            Assert.Equal(AvailabilityStatus.Available, history[0].ToStatus);
            Assert.Null(history[0].ChangedByUserId);
            Assert.Equal(AvailabilityStatus.Available, history[1].FromStatus);
            Assert.Equal(AvailabilityStatus.Sold, history[1].ToStatus);
            Assert.Equal(SellerId, history[1].ChangedByUserId);
        }

        [Fact]
        public void Sell_SoldItemByAnyone_ThrowsConflictBeforeCheckingWho()
        {
            var exception = Assert.Throws<ConflictException>(() => AvailabilityRules.Sell(Item(AvailabilityStatus.Sold), Guid.NewGuid(), Now));

            Assert.Equal("Item already sold.", exception.Message);
        }

        // ----- Expiry -----

        [Fact]
        public void ExpireReservation_HoldElapsed_ReleasesWithNoUserAndClearsTheHold()
        {
            var item = Reserved(untilMinutesFromNow: -1);

            var entry = AvailabilityRules.ExpireReservation(item, Now);

            Assert.NotNull(entry);
            Assert.Equal(AvailabilityStatus.Available, item.Status);
            Assert.Null(item.ReservedByUserId);
            Assert.Null(item.ReservedUntil);
            Assert.Equal(Now, item.UpdatedAt);
            Assert.Equal(AvailabilityStatus.Reserved, entry.FromStatus);
            Assert.Equal(AvailabilityStatus.Available, entry.ToStatus);
            Assert.Null(entry.ChangedByUserId);
            Assert.Equal(Now, entry.ChangedAt);
        }

        [Fact]
        public void ExpireReservation_HoldEndingExactlyNow_IsNotExpiredYet()
        {
            var item = Reserved(untilMinutesFromNow: 0);

            Assert.Null(AvailabilityRules.ExpireReservation(item, Now));
            Assert.Equal(AvailabilityStatus.Reserved, item.Status);
        }

        [Theory]
        [InlineData(AvailabilityStatus.Available)]
        [InlineData(AvailabilityStatus.Sold)]
        public void ExpireReservation_NotReserved_ReturnsNullEvenWithAStaleHoldTime(AvailabilityStatus status)
        {
            var item = Item(status);
            item.ReservedUntil = Now.AddDays(-1);

            Assert.Null(AvailabilityRules.ExpireReservation(item, Now));
            Assert.Equal(status, item.Status);
        }

        [Fact]
        public void ExpireReservation_ReservedWithNoHoldTime_ReturnsNull()
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedUntil = null;

            Assert.Null(AvailabilityRules.ExpireReservation(item, Now));
        }

        // ----- Seller checks -----

        [Fact]
        public void EnsureSeller_EmptyActor_ThrowsEvenIfTheItemHasNoSeller()
        {
            var item = Item(AvailabilityStatus.Available);
            item.SellerId = Guid.Empty;

            Assert.Throws<ForbiddenException>(() => AvailabilityRules.EnsureSeller(item, Guid.Empty));
        }

        private static ItemAvailability Reserved(int untilMinutesFromNow)
        {
            var item = Item(AvailabilityStatus.Reserved);
            item.ReservedByUserId = BuyerId;
            item.ReservedUntil = Now.AddMinutes(untilMinutesFromNow);
            return item;
        }

        private static Guid Actor(string who)
        {
            return who switch
            {
                "seller" => SellerId,
                "buyer" => BuyerId,
                "empty" => Guid.Empty,
                _ => OtherId
            };
        }

        private static ItemAvailability Item(AvailabilityStatus status)
        {
            return new ItemAvailability { ListingId = Guid.NewGuid(), SellerId = SellerId, Status = status };
        }
    }
}
