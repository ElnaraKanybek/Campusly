namespace CampusMarketplace.Catalog.Api.Contracts
{
    public sealed record CategoryItemDto(int Id, string Name, string Slug, string Description, bool IsActive);

    public sealed record CreateCategoryRequest(string Name, string Description);

    public sealed record UpdateCategoryRequest(string Name, string Description, bool IsActive);
}
