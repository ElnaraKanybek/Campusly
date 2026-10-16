using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.UnitTests.Domain
{
    public class AvailabilityRulesTests
    {
        private static readonly DateTime Now = new(2026, 10, 16, 12, 0, 0, DateTimeKind.Utc);
        private static readonly Guid SellerId = Guid.NewGuid();
        private static readonly Guid BuyerId = Guid.NewGuid();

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

        private static ItemAvailability Item(AvailabilityStatus status)
        {
            return new ItemAvailability { ListingId = Guid.NewGuid(), SellerId = SellerId, Status = status };
        }
    }
}
