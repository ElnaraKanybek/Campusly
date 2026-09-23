namespace CampusMarketplace.Api.Models
{
    public class ConversationWithUnread
    {
        public Conversation Conversation { get; set; } = new();

        public int UnreadCount { get; set; }
    }
}
