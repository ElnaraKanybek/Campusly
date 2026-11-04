namespace CampusMarketplace.Api.Authorization
{
    public interface ICurrentUser
    {
        Guid UserId { get; }
        string? Email { get; }
    }
}
