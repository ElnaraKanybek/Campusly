using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;

namespace CampusMarketplace.Listings.Domain.Services
{
    public static class ListingRules
    {
        public static void Validate(string title, string? description, decimal price, ItemCondition condition, string campus)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length < 3 || title.Trim().Length > 100)
            {
                throw new InvalidOperationException("Title must be between 3 and 100 characters.");
            }

            if (description is not null && description.Trim().Length > 1000)
            {
                throw new InvalidOperationException("Description cannot exceed 1000 characters.");
            }

            if (price < 0 || price > 100000)
            {
                throw new InvalidOperationException("Price must be between 0 and 100000.");
            }

            if (!Enum.IsDefined(condition))
            {
                throw new InvalidOperationException("Condition is not valid.");
            }

            if (string.IsNullOrWhiteSpace(campus) || campus.Trim().Length > 50)
            {
                throw new InvalidOperationException("Campus is required and cannot exceed 50 characters.");
            }
        }

        public static void EnsureSeller(Listing listing, Guid actingUserId)
        {
            if (actingUserId == Guid.Empty || listing.SellerId != actingUserId)
            {
                throw new ForbiddenException("Only the seller can change this listing.");
            }
        }

        // Editing after a sale would rewrite the record of what was sold.
        public static void EnsureEditable(ItemAvailability? availability)
        {
            if (availability is { Status: AvailabilityStatus.Sold })
            {
                throw new ConflictException("This listing has been sold and can no longer be edited.");
            }
        }
    }
}
