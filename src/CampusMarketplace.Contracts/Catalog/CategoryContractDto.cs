namespace CampusMarketplace.Contracts.Catalog
{
    public sealed record CategoryContractDto(
        int Id,
        string Name,
        string Slug,
        string? Description,
        bool IsActive);
}
