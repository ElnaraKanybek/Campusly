namespace CampusMarketplace.Client.Services
{
    // Shapes of the published search DTOs (docs/swagger.json).
    public sealed record SearchResultItem(Guid ListingId, string Title, string Snippet, decimal Price, string Condition, int CategoryId, string Campus, DateTime ListedAt);

    public sealed record PagedResult<T>(List<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);
}
