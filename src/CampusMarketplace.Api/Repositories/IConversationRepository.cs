using CampusMarketplace.Api.Models;

namespace CampusMarketplace.Api.Repositories
{
    public interface IConversationRepository
    {
        Task<List<ConversationWithUnread>> GetForUser(Guid userId);
        Task<Conversation?> GetById(Guid id);
        Task<Conversation?> GetByListingAndBuyer(Guid listingId, Guid buyerId);
        Task Add(Conversation conversation);
        Task Update(Conversation conversation);
    }
}
