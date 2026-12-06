using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;
using CampusMarketplace.Messaging.Domain.Services;

namespace CampusMarketplace.Messaging.UnitTests.Domain
{
    public class OwnershipRulesTests
    {
        private static readonly Guid SellerId = Guid.NewGuid();
        private static readonly Guid BuyerId = Guid.NewGuid();
        private static readonly Guid OtherUserId = Guid.NewGuid();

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
    }
}
