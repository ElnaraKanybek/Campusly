namespace CampusMarketplace.Client.Services
{
    // The API's public address, for things the browser loads itself such as listing photos.
    public sealed record ApiLocation(string BaseUrl)
    {
        public string Resolve(string path)
        {
            return BaseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
        }
    }
}
