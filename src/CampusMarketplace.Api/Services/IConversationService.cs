using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Services
{
    public interface IConversationService
    {
        Task<List<ConversationWithUnread>> GetForUser(Guid? userId);
        Task<ConversationWithUnread?> GetById(Guid id, Guid? userId);
        Task<(Conversation Conversation, bool Created)> Start(StartConversationRequest request);
        Task<List<Message>?> Messages(Guid id, Guid? userId, int page, int pageSize);
        Task<Message?> Send(Guid id, SendMessageRequest request);
        Task<bool> MarkRead(Guid id, MarkReadRequest request);
    }
}
