using CampusMarketplace.Listings.Domain.Enums;

namespace CampusMarketplace.Listings.Api.Contracts
{
    public sealed record AvailabilityItemDto(Guid ListingId, AvailabilityStatus Status, Guid SellerId, Guid? ReservedByUserId, DateTime? ReservedUntil, DateTime UpdatedAt);

    public sealed record AvailabilityHistoryDto(AvailabilityStatus FromStatus, AvailabilityStatus ToStatus, Guid? ChangedByUserId, DateTime ChangedAt);

    public sealed record CreateAvailabilityRequest(Guid ListingId);

    public sealed record ReserveRequest(int HoldHours = 24);

    public sealed record BatchAvailabilityRequest(List<Guid> ListingIds);
}
