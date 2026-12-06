namespace CampusMarketplace.Messaging.Domain.Entities
{
    public class Conversation
    {
        public Guid Id { get; set; }

        public Guid ListingId { get; set; }

        public Guid BuyerId { get; set; }

        public Guid SellerId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime LastMessageAt { get; set; }

        public List<Message> Messages { get; set; } = [];
    }
}
