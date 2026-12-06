using CampusMarketplace.Messaging.Domain.Entities;

namespace CampusMarketplace.Messaging.Data.Repositories
{
    public interface IMessageRepository
    {
        Task<List<Message>> GetPage(Guid conversationId, int page, int pageSize);
        Task<int> CountUnread(Guid conversationId, Guid userId);
        Task Add(Message message);
        Task MarkRead(Guid conversationId, Guid readerId, DateTime readAt);
    }
}
