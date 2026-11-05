namespace CampusMarketplace.Client.Services
{
    // Raised when the API answers 401; the pipeline turns it into a redirect to sign-in.
    public sealed class ApiUnauthorizedException() : Exception("The API rejected the access token.");
}
