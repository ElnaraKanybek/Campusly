using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Domain.Entities
{
    public class UserProfile
    {
        public Guid Id { get; set; }

        // The identity provider's stable "sub" for this person; links a token to a marketplace profile.
        [MaxLength(255)]
        public string? IdentitySubject { get; set; }

        [Required]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Campus { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        [MaxLength(500)]
        public string? Bio { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
