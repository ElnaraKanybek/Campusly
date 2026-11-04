using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;

namespace CampusMarketplace.Domain.Services
{
    public static class ConversationRules
    {
        public const int MaxBodyLength = 2000;

        public static void ValidateStart(Guid listingId, Guid buyerId, string? initialMessage)
        {
            if (listingId == Guid.Empty)
            {
                throw new InvalidOperationException("ListingId is required.");
            }

            if (buyerId == Guid.Empty)
            {
                throw new InvalidOperationException("BuyerId is required.");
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
