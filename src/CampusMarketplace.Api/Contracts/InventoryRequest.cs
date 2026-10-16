using CampusMarketplace.Domain.Enums;

namespace CampusMarketplace.Api.Contracts
{
    public sealed record AvailabilityItemDto(Guid ListingId, AvailabilityStatus Status, Guid SellerId, Guid? ReservedByUserId, DateTime? ReservedUntil, DateTime UpdatedAt);

    public sealed record AvailabilityHistoryDto(AvailabilityStatus FromStatus, AvailabilityStatus ToStatus, Guid? ChangedByUserId, DateTime ChangedAt);

    public sealed record CreateAvailabilityRequest(Guid ListingId, Guid SellerId);

    public sealed record ReserveRequest(Guid BuyerId, int HoldHours = 24);

    public sealed record StatusChangeRequest(Guid ActingUserId);

    public sealed record BatchAvailabilityRequest(List<Guid> ListingIds);
}
