namespace CampusMarketplace.Catalog.Api.Contracts
{
    public sealed record FilterOptionItemDto(string Value, string DisplayName);

    public sealed record PriceRangeItemDto(string Label, decimal? MinPrice, decimal? MaxPrice);

    public sealed record CategoryOptionItemDto(int Id, string Name);

    public sealed record FilterOptionsDto(List<FilterOptionItemDto> Conditions, List<FilterOptionItemDto> Campuses, List<PriceRangeItemDto> PriceRanges, List<CategoryOptionItemDto> Categories);

    public sealed record FilterCriteriaRequest(decimal? MinPrice, decimal? MaxPrice, string? Condition, int? CategoryId, string? Campus);

    public sealed record FilterValidationDto(bool IsValid, List<string> Errors, FilterCriteriaRequest Normalized);
}
