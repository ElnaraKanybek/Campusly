using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.UnitTests.Domain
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
        [InlineData("buyer")]
        [InlineData("seller")]
        public void ConversationEnsureParticipant_Participant_DoesNotThrow(string participant)
        {
            var callerId = participant == "buyer" ? BuyerId : SellerId;
            var conversation = new Conversation { BuyerId = BuyerId, SellerId = SellerId };

            ConversationRules.EnsureParticipant(conversation, callerId);
        }

        [Theory]
        [InlineData("empty caller")]
        [InlineData("other user")]
        public void ConversationEnsureParticipant_NonParticipant_ThrowsForbidden(string caller)
        {
            var callerId = caller == "empty caller" ? Guid.Empty : OtherUserId;
            var conversation = new Conversation { BuyerId = BuyerId, SellerId = SellerId };

            Assert.Throws<ForbiddenException>(() => ConversationRules.EnsureParticipant(conversation, callerId));
        }

        [Fact]
        public void UserEnsureSelf_Owner_DoesNotThrow()
        {
            UserRules.EnsureSelf(new UserProfile { Id = SellerId }, SellerId);
        }

        [Theory]
        [InlineData("empty caller")]
        [InlineData("other user")]
        public void UserEnsureSelf_NonOwner_ThrowsForbidden(string caller)
        {
            var callerId = caller == "empty caller" ? Guid.Empty : OtherUserId;

            Assert.Throws<ForbiddenException>(() => UserRules.EnsureSelf(new UserProfile { Id = SellerId }, callerId));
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
