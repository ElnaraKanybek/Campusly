using Microsoft.IdentityModel.JsonWebTokens;

namespace CampusMarketplace.Client.Services
{
    // Reads the scope claim from the access token so the UI can hide screens the user cannot use.
    // This is only a convenience: the API re-checks every scope, so a doctored token gains nothing.
    public interface IAccessTokenScopes
    {
        Task<bool> Has(string scope);
    }

    public sealed class AccessTokenScopes(IAccessTokenProvider tokens) : IAccessTokenScopes
    {
        public async Task<bool> Has(string scope)
        {
            var token = await tokens.GetAccessToken();
            return token is not null && Parse(token).Contains(scope);
        }

        public static HashSet<string> Parse(string token)
        {
            try
            {
                var value = new JsonWebToken(token).TryGetPayloadValue<string>("scope", out var scopes) ? scopes : null;
                return (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            }
            catch (ArgumentException)
            {
                return [];
            }
        }
    }
}
