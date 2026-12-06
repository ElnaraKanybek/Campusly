using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Messaging.Domain.Entities
{
    public class Message
    {
        public Guid Id { get; set; }

        public Guid ConversationId { get; set; }

        public Guid SenderId { get; set; }

        [Required]
        [MaxLength(2000)]
        public string Body { get; set; } = string.Empty;

        public DateTime SentAt { get; set; }

        public DateTime? ReadAt { get; set; }
    }
}
