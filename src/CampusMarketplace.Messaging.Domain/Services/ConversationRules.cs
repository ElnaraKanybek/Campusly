using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;

namespace CampusMarketplace.Messaging.Domain.Services
{
    public static class ConversationRules
    {
        public const int MaxBodyLength = 2000;

        // Pass sellerId once the listing is loaded to also reject a seller messaging themselves.
        public static void ValidateStart(Guid listingId, Guid buyerId, string? initialMessage, Guid? sellerId = null)
        {
            if (listingId == Guid.Empty)
            {
                throw new InvalidOperationException("ListingId is required.");
            }

            if (buyerId == Guid.Empty)
            {
                throw new InvalidOperationException("BuyerId is required.");
            }

            if (sellerId is not null && buyerId == sellerId)
            {
                throw new InvalidOperationException("Sellers cannot start a conversation about their own listing.");
            }

            if (initialMessage is not null && initialMessage.Trim().Length > MaxBodyLength)
            {
                throw new InvalidOperationException($"InitialMessage cannot exceed {MaxBodyLength} characters.");
            }
        }

        public static void ValidateBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > MaxBodyLength)
            {
                throw new InvalidOperationException($"Body must be between 1 and {MaxBodyLength} characters.");
            }
        }

        public static void EnsureParticipant(Conversation conversation, Guid userId)
        {
            if (userId == Guid.Empty || (userId != conversation.BuyerId && userId != conversation.SellerId))
            {
                throw new ForbiddenException("User is not a participant in this conversation.");
            }
        }
    }
}
