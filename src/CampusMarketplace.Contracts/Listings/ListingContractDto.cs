namespace CampusMarketplace.Contracts.Listings
{
    public sealed record ListingContractDto(
        Guid Id,
        string Title,
        string Description,
        decimal Price,
        string Condition,
        int CategoryId,
        Guid SellerId,
        string Campus,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
