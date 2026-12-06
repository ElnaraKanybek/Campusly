using CampusMarketplace.Messaging.Data.Context;
using CampusMarketplace.Messaging.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Messaging.Data.Repositories
{
    public sealed class ConversationRepository(MessagingDbContext context) : IConversationRepository
    {
        public async Task<List<ConversationWithUnread>> GetForUser(Guid userId)
        {
            return await context.Conversations.AsNoTracking()
                .Where(c => c.BuyerId == userId || c.SellerId == userId)
                .OrderByDescending(c => c.LastMessageAt)
                .Select(c => new ConversationWithUnread
                {
                    Conversation = c,
                    UnreadCount = c.Messages.Count(m => m.SenderId != userId && m.ReadAt == null)
                })
                .ToListAsync();
        }

        public async Task<Conversation?> GetById(Guid id)
        {
            return await context.Conversations.FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<Conversation?> GetByListingAndBuyer(Guid listingId, Guid buyerId)
        {
            return await context.Conversations.FirstOrDefaultAsync(c => c.ListingId == listingId && c.BuyerId == buyerId);
        }

        public async Task Add(Conversation conversation)
        {
            context.Conversations.Add(conversation);
            await context.SaveChangesAsync();
        }

        public async Task Update(Conversation conversation)
        {
            context.Conversations.Update(conversation);
            await context.SaveChangesAsync();
        }
    }
}
