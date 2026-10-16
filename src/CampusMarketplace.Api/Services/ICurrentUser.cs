namespace CampusMarketplace.Api.Services
{
    // The caller as asserted by the validated access token. Never populated from request bodies or custom headers.
    public interface ICurrentUser
    {
        // The token's "sub" claim. Throws UnauthorizedAccessException when there is no authenticated caller.
        string Subject { get; }

        string? Email { get; }
    }
}
