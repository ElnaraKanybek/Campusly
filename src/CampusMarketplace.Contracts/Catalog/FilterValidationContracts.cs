namespace CampusMarketplace.Contracts.Catalog
{
    public sealed record FilterValidationRequestDto(
        decimal? MinPrice,
        decimal? MaxPrice,
        string? Condition,
        int? CategoryId,
        string? Campus);

    public sealed record FilterValidationResultDto(
        bool IsValid,
        List<string> Errors,
        FilterValidationRequestDto? Normalized);
}
