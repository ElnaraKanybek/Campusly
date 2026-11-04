using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Domain.Entities
{
    public class UserCredential
    {
        public Guid Id { get; set; }

        public Guid UserId { get; set; }

        [Required]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime? LastLoginAt { get; set; }

        public int FailedLoginCount { get; set; }

        public DateTime? LockedUntil { get; set; }
    }
}
