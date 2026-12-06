using CampusMarketplace.Messaging.Api.Contracts;
using CampusMarketplace.Messaging.Domain.Entities;

namespace CampusMarketplace.Messaging.Api.Services
{
    public interface IConversationService
    {
        Task<List<ConversationWithUnread>> GetForUser();
        Task<ConversationWithUnread?> GetById(Guid id);
        Task<(Conversation Conversation, bool Created)> Start(StartConversationRequest request);
        Task<List<Message>?> Messages(Guid id, int page, int pageSize);
        Task<Message?> Send(Guid id, SendMessageRequest request);
        Task<bool> MarkRead(Guid id);
    }
}
