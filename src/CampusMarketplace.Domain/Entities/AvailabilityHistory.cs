using CampusMarketplace.Domain.Enums;

namespace CampusMarketplace.Domain.Entities
{
    public class AvailabilityHistory
    {
        public Guid Id { get; set; }

        public Guid ListingId { get; set; }

        public AvailabilityStatus FromStatus { get; set; }

        public AvailabilityStatus ToStatus { get; set; }

        public Guid? ChangedByUserId { get; set; }

        public DateTime ChangedAt { get; set; }
    }
}
