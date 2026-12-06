namespace CampusMarketplace.Client.Services
{
    public sealed class ServiceRoutingHandler(Uri catalogBaseUri, Uri listingsBaseUri, Uri messagingBaseUri) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri is not null)
            {
                var relative = request.RequestUri.IsAbsoluteUri
                    ? request.RequestUri.PathAndQuery.TrimStart('/')
                    : request.RequestUri.ToString().TrimStart('/');

                var targetBase = ResolveBaseUri(relative);
                if (targetBase is not null)
                {
                    request.RequestUri = new Uri(targetBase, relative);
                }
            }

            return base.SendAsync(request, cancellationToken);
        }

        public Uri? ResolveBaseUri(string relativePath)
        {
            if (relativePath.StartsWith("api/users", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("api/categories", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("api/filters", StringComparison.OrdinalIgnoreCase))
            {
                return catalogBaseUri;
            }

            if (relativePath.StartsWith("api/listings", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("api/inventory", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("api/search", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("api/media", StringComparison.OrdinalIgnoreCase))
            {
                return listingsBaseUri;
            }

            if (relativePath.StartsWith("api/conversations", StringComparison.OrdinalIgnoreCase))
            {
                return messagingBaseUri;
            }

            return null;
        }
    }
}
