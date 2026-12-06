namespace CampusMarketplace.Contracts.Catalog
{
    public sealed record UserContractDto(
        Guid Id,
        string Email,
        string FirstName,
        string LastName,
        string Campus,
        string? PhoneNumber,
        string? Bio,
        bool IsActive,
        DateTime CreatedAt,
        bool HasProfilePicture);

    public sealed record UserSummaryContractDto(
        Guid Id,
        string FirstName,
        string LastName,
        string Campus);
}
