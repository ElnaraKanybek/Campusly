using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.UnitTests.Domain
{
    public class OwnershipRulesTests
    {
        private static readonly Guid SellerId = Guid.NewGuid();
        private static readonly Guid BuyerId = Guid.NewGuid();
        private static readonly Guid OtherUserId = Guid.NewGuid();

        [Fact]
        public void ListingEnsureSeller_Seller_DoesNotThrow()
        {
            ListingRules.EnsureSeller(new Listing { SellerId = SellerId }, SellerId);
        }

        [Theory]
        [InlineData("empty caller")]
        [InlineData("other user")]
        public void ListingEnsureSeller_NonSeller_ThrowsForbidden(string caller)
        {
            var callerId = caller == "empty caller" ? Guid.Empty : OtherUserId;

            Assert.Throws<ForbiddenException>(() => ListingRules.EnsureSeller(new Listing { SellerId = SellerId }, callerId));
        }

        [Theory]
        [InlineData("seller")]
        [InlineData("reserved buyer")]
        public void AvailabilityEnsureSellerOrBuyer_AllowedParty_DoesNotThrow(string party)
        {
            var callerId = party == "seller" ? SellerId : BuyerId;
            var item = new ItemAvailability { SellerId = SellerId, ReservedByUserId = BuyerId };

            AvailabilityRules.EnsureSellerOrBuyer(item, callerId);
        }

        [Theory]
        [InlineData("empty caller")]
        [InlineData("unrelated user")]
        public void AvailabilityEnsureSellerOrBuyer_NonParty_ThrowsForbidden(string caller)
        {
            var callerId = caller == "empty caller" ? Guid.Empty : OtherUserId;
            var item = new ItemAvailability { SellerId = SellerId, ReservedByUserId = BuyerId };

            Assert.Throws<ForbiddenException>(() => AvailabilityRules.EnsureSellerOrBuyer(item, callerId));
        }

        [Fact]
        public void AvailabilityEnsureSeller_BuyerSwappedWithSeller_ThrowsForbidden()
        {
            var item = new ItemAvailability { SellerId = SellerId, ReservedByUserId = BuyerId };

            Assert.Throws<ForbiddenException>(() => AvailabilityRules.EnsureSeller(item, BuyerId));
        }

        [Fact]
        public void AvailabilityEnsureSeller_Seller_DoesNotThrowWhenBuyerIsReserved()
        {
            var item = new ItemAvailability { SellerId = SellerId, ReservedByUserId = BuyerId };

            AvailabilityRules.EnsureSeller(item, SellerId);
        }
    }
}
