using System.Net;
using System.Net.Http.Headers;

namespace CampusMarketplace.Client.Services
{
    public sealed class BearerTokenHandler(IAccessTokenProvider tokens) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var token = await tokens.GetAccessToken();
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                response.Dispose();
                throw new ApiUnauthorizedException();
            }

            return response;
        }
    }
}
