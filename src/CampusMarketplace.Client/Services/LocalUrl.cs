namespace CampusMarketplace.Client.Services
{
    public static class LocalUrl
    {
        // Only same-site paths are honoured so a crafted returnUrl cannot bounce the user to another site.
        public static string Local(string? url)
        {
            return !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\")
                ? url
                : "/";
        }
    }
}
