using CampusMarketplace.Listings.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Listings.Domain.Entities
{
    public class Listing
    {
        public Guid Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string Description { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public ItemCondition Condition { get; set; }

        public int CategoryId { get; set; }

        public Guid SellerId { get; set; }

        [Required]
        [MaxLength(50)]
        public string Campus { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public bool IsDeleted { get; set; }
    }
}
