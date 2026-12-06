namespace CampusMarketplace.Listings.Api.Contracts
{
    public sealed record SearchListingsRequest(string? Q, decimal? MinPrice, decimal? MaxPrice, string? Condition, int? CategoryId, string? Campus, string Sort, int Page, int PageSize);

    public sealed record SearchResultItemDto(Guid ListingId, string Title, string Snippet, decimal Price, string Condition, int CategoryId, string Campus, DateTime ListedAt);

    public sealed record PagedResultDto<T>(List<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);
}
