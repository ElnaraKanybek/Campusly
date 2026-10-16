using CampusMarketplace.Domain.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using TokenValidationResult = CampusMarketplace.Domain.Entities.TokenValidationResult;

namespace CampusMarketplace.Api.Services
{
    public sealed class TokenGenerator(IConfiguration configuration) : ITokenGenerator
    {
        private readonly JsonWebTokenHandler handler = new();

        private string Issuer => configuration["Jwt:Issuer"]!;

        private string Audience => configuration["Jwt:Audience"]!;

        private SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!));

        public (string Token, DateTime ExpiresAt) CreateAccessToken(UserCredential credential)
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(configuration.GetValue("Jwt:AccessTokenMinutes", 60));

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = expiresAt,
                Claims = new Dictionary<string, object>
                {
                    [JwtRegisteredClaimNames.Sub] = credential.UserId.ToString(),
                    [JwtRegisteredClaimNames.Email] = credential.Email,
                    [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString()
                },
                SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256)
            };

            return (handler.CreateToken(descriptor), expiresAt);
        }

        public DateTime RefreshTokenExpiry(DateTime issuedAt)
        {
            return issuedAt.AddDays(configuration.GetValue("Jwt:RefreshTokenDays", 7));
        }

        public string CreateOpaqueToken()
        {
            return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(64));
        }

        public string Hash(string token)
        {
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        public async Task<TokenValidationResult> ValidateAccessToken(string accessToken)
        {
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return new TokenValidationResult { IsValid = false };
            }

            var parameters = new TokenValidationParameters
            {
                ValidIssuer = Issuer,
                ValidAudience = Audience,
                IssuerSigningKey = SigningKey,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };

            var result = await handler.ValidateTokenAsync(accessToken, parameters);
            if (!result.IsValid || result.SecurityToken is not JsonWebToken token)
            {
                return new TokenValidationResult { IsValid = false };
            }

            return new TokenValidationResult
            {
                IsValid = true,
                UserId = Guid.TryParse(token.Subject, out var userId) ? userId : null,
                Email = token.TryGetPayloadValue<string>(JwtRegisteredClaimNames.Email, out var email) ? email : null,
                ExpiresAt = token.ValidTo
            };
        }
    }
}
