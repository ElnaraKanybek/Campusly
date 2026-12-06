using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Catalog.Domain.Entities
{
    public class UserProfile
    {
        public Guid Id { get; set; }

        [MaxLength(256)]
        public string IdentitySubject { get; set; } = string.Empty;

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

        // Name of the file in the private profile-picture store; never a path and never a URL.
        [MaxLength(100)]
        public string? ProfilePictureFileName { get; set; }

        [MaxLength(50)]
        public string? ProfilePictureContentType { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
