using CampusMarketplace.Messaging.Api.Contracts;
using CampusMarketplace.Messaging.Domain.Entities;

namespace CampusMarketplace.Messaging.Api.Controllers
{
    public static class DtoMappings
    {
        public static ConversationItemDto ToDto(this Conversation conversation, int unreadCount = 0)
        {
            return new ConversationItemDto(conversation.Id, conversation.ListingId, conversation.BuyerId, conversation.SellerId, conversation.CreatedAt, conversation.LastMessageAt, unreadCount);
        }

        public static ConversationItemDto ToDto(this ConversationWithUnread item)
        {
            return item.Conversation.ToDto(item.UnreadCount);
        }

        public static MessageItemDto ToDto(this Message message)
        {
            return new MessageItemDto(message.Id, message.ConversationId, message.SenderId, message.Body, message.SentAt, message.ReadAt);
        }
    }
}
