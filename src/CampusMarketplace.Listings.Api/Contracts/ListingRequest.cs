using CampusMarketplace.Listings.Domain.Enums;

namespace CampusMarketplace.Listings.Api.Contracts
{
    public sealed record ListingItemDto(Guid Id, string Title, string Description, decimal Price, ItemCondition Condition, int CategoryId, Guid SellerId, string Campus, DateTime CreatedAt, DateTime UpdatedAt);

    public sealed record CreateListingRequest(string Title, string Description, decimal Price, ItemCondition Condition, int CategoryId, string Campus);

    public sealed record UpdateListingRequest(string Title, string Description, decimal Price, ItemCondition Condition, int CategoryId, string Campus);
}
