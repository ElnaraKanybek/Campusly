using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IMessageRepository
    {
        Task<List<Message>> GetPage(Guid conversationId, int page, int pageSize);
        Task<int> CountUnread(Guid conversationId, Guid userId);
        Task Add(Message message);
        Task MarkRead(Guid conversationId, Guid readerId, DateTime readAt);
    }
}
