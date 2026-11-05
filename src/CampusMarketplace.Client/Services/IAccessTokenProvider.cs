namespace CampusMarketplace.Client.Services
{
    public interface IAccessTokenProvider
    {
        Task<string?> GetAccessToken();
    }
}
