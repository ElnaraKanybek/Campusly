namespace CampusMarketplace.Messaging.Api.Authorization
{
    public interface ICurrentUser
    {
        string Subject { get; }
        Guid UserId { get; }
        string? Email { get; }
    }
}
