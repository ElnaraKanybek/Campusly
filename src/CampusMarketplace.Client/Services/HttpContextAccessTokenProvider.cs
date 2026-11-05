using Microsoft.AspNetCore.Authentication;

namespace CampusMarketplace.Client.Services
{
    // The token lives in the sign-in cookie (SaveTokens), never in the browser's JavaScript.
    public sealed class HttpContextAccessTokenProvider(IHttpContextAccessor httpContextAccessor) : IAccessTokenProvider
    {
        public async Task<string?> GetAccessToken()
        {
            var context = httpContextAccessor.HttpContext;
            return context is null ? null : await context.GetTokenAsync("access_token");
        }
    }
}
