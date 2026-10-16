using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface ITokenGenerator
    {
        (string Token, DateTime ExpiresAt) CreateAccessToken(UserCredential credential);
        DateTime RefreshTokenExpiry(DateTime issuedAt);
        string CreateOpaqueToken();
        string Hash(string token);
        Task<TokenValidationResult> ValidateAccessToken(string accessToken);
    }
}
