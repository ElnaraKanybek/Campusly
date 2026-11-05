namespace CampusMarketplace.Client.Services
{
    // Shapes of the published filter DTOs (docs/swagger.json); the client talks to the API only over HTTP.
    public sealed record FilterOptionItem(string Value, string DisplayName);

    public sealed record PriceRangeItem(string Label, decimal? MinPrice, decimal? MaxPrice);

    public sealed record CategoryOptionItem(int Id, string Name);

    public sealed record FilterOptions(List<FilterOptionItem> Conditions, List<FilterOptionItem> Campuses, List<PriceRangeItem> PriceRanges, List<CategoryOptionItem> Categories);

    public sealed record FilterCriteria(decimal? MinPrice, decimal? MaxPrice, string? Condition, int? CategoryId, string? Campus);

    public sealed record FilterValidation(bool IsValid, List<string> Errors, FilterCriteria Normalized);
}
