using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace CampusMarketplace.IntegrationTests
{
    // Stands in for the identity provider: mints RS256 access tokens the API is configured to trust in tests.
    public static class TestTokens
    {
        public const string Issuer = "https://idp.test.campusly/realms/campusly";
        public const string Audience = "campusly-api";
        public const string KeyId = "campusly-test-key";

        public static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = KeyId };

        // Same key id, different key material: the signature check, not the key lookup, must reject it.
        public static readonly RsaSecurityKey ForeignKey = new(RSA.Create(2048)) { KeyId = KeyId };

        public static string Create(
            string scopes,
            string? subject = null,
            string? email = null,
            string issuer = Issuer,
            string audience = Audience,
            DateTime? expires = null,
            SecurityKey? signingKey = null,
            bool includeSubject = true)
        {
            subject ??= Guid.NewGuid().ToString();
            var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(5);
            var claims = new Dictionary<string, object>
            {
                ["scope"] = scopes,
                ["email"] = email ?? $"{subject}@example.edu"
            };

            if (includeSubject)
            {
                claims["sub"] = subject;
            }

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                IssuedAt = expiresAt.AddMinutes(-10),
                NotBefore = expiresAt.AddMinutes(-10),
                Expires = expiresAt,
                Claims = claims,
                SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.RsaSha256)
            };

            return new JsonWebTokenHandler().CreateToken(descriptor);
        }

        public static string Unsigned(string scopes)
        {
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = Audience,
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = new Dictionary<string, object> { ["scope"] = scopes, ["sub"] = Guid.NewGuid().ToString() }
            };

            return new JsonWebTokenHandler().CreateToken(descriptor);
        }
    }
}
