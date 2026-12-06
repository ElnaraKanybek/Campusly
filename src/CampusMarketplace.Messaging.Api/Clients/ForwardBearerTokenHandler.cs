using System.Net.Http.Headers;

namespace CampusMarketplace.Messaging.Api.Clients
{
    public sealed class ForwardBearerTokenHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization is null)
            {
                var header = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
                if (!string.IsNullOrWhiteSpace(header)
                    && AuthenticationHeaderValue.TryParse(header, out var parsed)
                    && string.Equals(parsed.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.Authorization = parsed;
                }
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
