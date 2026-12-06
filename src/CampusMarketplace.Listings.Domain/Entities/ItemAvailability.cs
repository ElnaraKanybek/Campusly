using CampusMarketplace.Listings.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Listings.Domain.Entities
{
    public class ItemAvailability
    {
        [Key]
        public Guid ListingId { get; set; }

        public AvailabilityStatus Status { get; set; }

        public Guid SellerId { get; set; }

        public Guid? ReservedByUserId { get; set; }

        public DateTime? ReservedUntil { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        [Timestamp]
        public byte[] RowVersion { get; set; } = [];
    }
}
