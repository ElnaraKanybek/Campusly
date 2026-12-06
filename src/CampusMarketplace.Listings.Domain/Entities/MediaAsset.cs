using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Listings.Domain.Entities
{
    public class MediaAsset
    {
        public Guid Id { get; set; }

        public Guid ListingId { get; set; }

        public Guid UploadedByUserId { get; set; }

        [Required]
        [MaxLength(255)]
        public string OriginalFileName { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string StoredFileName { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string ContentType { get; set; } = string.Empty;

        public long SizeBytes { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime UploadedAt { get; set; }
    }
}
