using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Domain.Entities
{
    public class RefreshSession
    {
        public Guid Id { get; set; }

        public Guid UserId { get; set; }

        [Required]
        [MaxLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime ExpiresAt { get; set; }

        public DateTime? RevokedAt { get; set; }
    }
}
