using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;
using CampusMarketplace.Messaging.Domain.Services;

namespace CampusMarketplace.Messaging.UnitTests.Domain
{
    public class ConversationRulesTests
    {
        private static readonly Guid Buyer = Guid.NewGuid();
        private static readonly Guid Seller = Guid.NewGuid();

        [Fact]
        public void ValidateStart_BuyerIsTheSeller_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                ConversationRules.ValidateStart(Guid.NewGuid(), Seller, null, Seller));

            Assert.Equal("Sellers cannot start a conversation about their own listing.", exception.Message);
        }

        [Fact]
        public void ValidateStart_DifferentBuyerAndSeller_DoesNotThrow()
        {
            ConversationRules.ValidateStart(Guid.NewGuid(), Buyer, "Is this still available?", Seller);
        }

        [Fact]
        public void ValidateStart_SellerNotKnownYet_OnlyChecksInput()
        {
            ConversationRules.ValidateStart(Guid.NewGuid(), Buyer, null);
        }

        [Fact]
        public void ValidateStart_EmptyListingId_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ConversationRules.ValidateStart(Guid.Empty, Buyer, null));

            Assert.Equal("ListingId is required.", exception.Message);
        }

        [Fact]
        public void ValidateStart_EmptyBuyerId_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ConversationRules.ValidateStart(Guid.NewGuid(), Guid.Empty, null));

            Assert.Equal("BuyerId is required.", exception.Message);
        }

        [Fact]
        public void ValidateStart_InitialMessage2000Characters_DoesNotThrow()
        {
            ConversationRules.ValidateStart(Guid.NewGuid(), Buyer, new string('a', 2000), Seller);
        }

        [Fact]
        public void ValidateStart_InitialMessage2001Characters_Throws()
        {
            Assert.Throws<InvalidOperationException>(() =>
                ConversationRules.ValidateStart(Guid.NewGuid(), Buyer, new string('a', 2001), Seller));
        }

        [Fact]
        public void ValidateStart_NullInitialMessage_DoesNotThrow()
        {
            ConversationRules.ValidateStart(Guid.NewGuid(), Buyer, null, Seller);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public void ValidateBody_BlankOrWhitespaceOnly_Throws(string body)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ConversationRules.ValidateBody(body));

            Assert.Equal("Body must be between 1 and 2000 characters.", exception.Message);
        }

        [Fact]
        public void ValidateBody_SingleCharacter_DoesNotThrow()
        {
            ConversationRules.ValidateBody("a");
        }

        [Fact]
        public void ValidateBody_Exactly2000Characters_DoesNotThrow()
        {
            ConversationRules.ValidateBody(new string('a', 2000));
        }

        [Fact]
        public void ValidateBody_2001Characters_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ConversationRules.ValidateBody(new string('a', 2001)));
        }

        [Fact]
        public void ValidateBody_PaddedBodyWithin2000_MeasuresTrimmedLength()
        {
            ConversationRules.ValidateBody("  " + new string('a', 2000) + "  ");
        }

        [Fact]
        public void EnsureParticipant_Buyer_DoesNotThrow()
        {
            ConversationRules.EnsureParticipant(NewConversation(), Buyer);
        }

        [Fact]
        public void EnsureParticipant_Seller_DoesNotThrow()
        {
            ConversationRules.EnsureParticipant(NewConversation(), Seller);
        }

        [Fact]
        public void EnsureParticipant_Stranger_ThrowsForbidden()
        {
            var exception = Assert.Throws<ForbiddenException>(() => ConversationRules.EnsureParticipant(NewConversation(), Guid.NewGuid()));

            Assert.Equal("User is not a participant in this conversation.", exception.Message);
        }

        [Fact]
        public void EnsureParticipant_EmptyGuidCaller_ThrowsForbidden()
        {
            Assert.Throws<ForbiddenException>(() => ConversationRules.EnsureParticipant(NewConversation(), Guid.Empty));
        }

        [Fact]
        public void EnsureParticipant_EmptyGuidCallerAndEmptyConversationIds_StillThrowsForbidden()
        {
            Assert.Throws<ForbiddenException>(() => ConversationRules.EnsureParticipant(new Conversation(), Guid.Empty));
        }

        private static Conversation NewConversation()
        {
            return new Conversation { Id = Guid.NewGuid(), ListingId = Guid.NewGuid(), BuyerId = Buyer, SellerId = Seller };
        }
    }
}
