using CampusMarketplace.Messaging.Data.Context;
using CampusMarketplace.Messaging.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Messaging.Data.Repositories
{
    public sealed class MessageRepository(MessagingDbContext context) : IMessageRepository
    {
        public async Task<List<Message>> GetPage(Guid conversationId, int page, int pageSize)
        {
            return await context.Messages.AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.SentAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        public async Task<int> CountUnread(Guid conversationId, Guid userId)
        {
            return await context.Messages.CountAsync(m => m.ConversationId == conversationId && m.SenderId != userId && m.ReadAt == null);
        }

        public async Task Add(Message message)
        {
            context.Messages.Add(message);
            await context.SaveChangesAsync();
        }

        public async Task MarkRead(Guid conversationId, Guid readerId, DateTime readAt)
        {
            await context.Messages
                .Where(m => m.ConversationId == conversationId && m.SenderId != readerId && m.ReadAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.ReadAt, readAt));
        }
    }
}
