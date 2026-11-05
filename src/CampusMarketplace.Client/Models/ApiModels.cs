namespace CampusMarketplace.Client.Models
{
    // Mirrors of the API's published DTOs. The client never references the API project, so these are
    // the only shapes it knows about.
    public sealed record UserItem(Guid Id, string Email, string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio, bool IsActive, DateTime CreatedAt);

    public sealed record UserSummary(Guid Id, string FirstName, string LastName, string Campus);

    public sealed record CreateUserBody(string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);

    public sealed record UpdateUserBody(string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);

    public sealed record CategoryItem(int Id, string Name, string Slug, string Description, bool IsActive);

    public sealed record CreateCategoryBody(string Name, string Description);

    public sealed record UpdateCategoryBody(string Name, string Description, bool IsActive);

    public sealed record ListingItem(Guid Id, string Title, string Description, decimal Price, string Condition, int CategoryId, Guid SellerId, string Campus, DateTime CreatedAt, DateTime UpdatedAt);
}
