namespace CampusMarketplace.Catalog.Api.Authorization
{
    public interface ICurrentUser
    {
        string Subject { get; }
        Guid UserId { get; }
        string? Email { get; }
    }
}
