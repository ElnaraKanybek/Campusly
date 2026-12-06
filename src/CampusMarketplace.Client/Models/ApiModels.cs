namespace CampusMarketplace.Client.Models
{
    // Mirrors of the API's published DTOs. The client never references the API project, so these are
    // the only shapes it knows about.
    public sealed record PictureContent(byte[] Bytes, string ContentType);

    public sealed record UserItem(Guid Id, string Email, string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio, bool IsActive, DateTime CreatedAt, bool HasProfilePicture = false);

    public sealed record UserSummary(Guid Id, string FirstName, string LastName, string Campus);

    public sealed record CreateUserBody(string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);

    public sealed record UpdateUserBody(string FirstName, string LastName, string Campus, string? PhoneNumber, string? Bio);

    public sealed record CategoryItem(int Id, string Name, string Slug, string Description, bool IsActive);

    public sealed record CreateCategoryBody(string Name, string Description);

    public sealed record UpdateCategoryBody(string Name, string Description, bool IsActive);

    public sealed record ListingItem(Guid Id, string Title, string Description, decimal Price, string Condition, int CategoryId, Guid SellerId, string Campus, DateTime CreatedAt, DateTime UpdatedAt);

    public sealed record CreateListingBody(string Title, string Description, decimal Price, string Condition, int CategoryId, string Campus);

    public sealed record UpdateListingBody(string Title, string Description, decimal Price, string Condition, int CategoryId, string Campus);

    public sealed record ReorderBody(List<Guid> OrderedIds);

    public sealed record MediaItem(Guid Id, Guid ListingId, string OriginalFileName, string ContentType, long SizeBytes, int DisplayOrder, DateTime UploadedAt, string ContentUrl);

    // Only what the screens read from the availability DTO; the status arrives as a string (Available, Reserved, Sold).
    public sealed record AvailabilityItem(Guid ListingId, string Status);

    public sealed record BatchAvailabilityBody(List<Guid> ListingIds);
}
