namespace CampusMarketplace.Contracts.Common
{
    public sealed record ErrorResponseDto(string Error);

    public sealed record ValidationErrorResponseDto(List<string> Errors);

    public sealed record HealthResponseDto(
        string Service,
        string Status,
        string Database,
        DateTime Timestamp);
}
