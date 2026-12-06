using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Stands in for Keycloak: signs RS256 access tokens with a key that exists only for this test run,
    // so auth tests never reach a real provider and no signing key is ever committed.
    public static class TestTokenIssuer
    {
        // The .invalid TLD is reserved and never resolves, so a missed discovery call fails loudly.
        public const string Issuer = "https://test-issuer.campusly.invalid/realms/campusly";
        public const string Audience = "campusly-api";

        private static readonly RsaSecurityKey SigningKey = NewKey("test-signing-key");
        private static readonly RsaSecurityKey ForeignKey = NewKey("foreign-key");
        private static readonly JsonWebTokenHandler Handler = new();

        public static TokenValidationParameters ValidationParameters => new()
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = SigningKey,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.Zero
        };

        public static string Valid(Guid subject, params string[] scopes)
        {
            return Create(subject, scopes);
        }

        public static string MissingScope(Guid subject)
        {
            return Create(subject, []);
        }

        public static string Expired(Guid subject, params string[] scopes)
        {
            var now = DateTime.UtcNow;
            // Well past any default clock skew, so it stays expired even if ClockSkew = 0 stopped applying.
            return Create(subject, scopes, notBefore: now.AddHours(-2), expires: now.AddHours(-1));
        }

        public static string WrongIssuer(Guid subject, params string[] scopes)
        {
            return Create(subject, scopes, issuer: "https://someone-else.campusly.invalid/realms/campusly");
        }

        public static string WrongAudience(Guid subject, params string[] scopes)
        {
            return Create(subject, scopes, audience: "some-other-api");
        }

        public static string BadlySigned(Guid subject, params string[] scopes)
        {
            return Create(subject, scopes, key: ForeignKey);
        }

        // Signature verifies against the real key, but RS512 is not the pinned algorithm.
        public static string WrongAlgorithm(Guid subject, params string[] scopes)
        {
            return Create(subject, scopes, algorithm: SecurityAlgorithms.RsaSha512);
        }

        public static string NotYetValid(Guid subject, params string[] scopes)
        {
            var now = DateTime.UtcNow;
            return Create(subject, scopes, notBefore: now.AddHours(1), expires: now.AddHours(2));
        }

        // A JWT whose header says `alg: none` and carries no signature: the classic "skip the signature check" attack.
        public static string Unsigned(Guid subject, params string[] scopes)
        {
            var now = DateTimeOffset.UtcNow;
            var header = new Dictionary<string, object> { ["alg"] = "none", ["typ"] = "JWT" };
            var payload = new Dictionary<string, object>
            {
                ["iss"] = Issuer,
                ["aud"] = Audience,
                ["sub"] = subject.ToString(),
                ["scope"] = string.Join(' ', scopes),
                ["nbf"] = now.ToUnixTimeSeconds(),
                ["exp"] = now.AddMinutes(5).ToUnixTimeSeconds()
            };

            return $"{Encode(header)}.{Encode(payload)}.";
        }

        public static string NoSubject(params string[] scopes)
        {
            return Create(null, scopes);
        }

        private static string Create(
            Guid? subject,
            string[] scopes,
            string issuer = Issuer,
            string audience = Audience,
            RsaSecurityKey? key = null,
            DateTime? notBefore = null,
            DateTime? expires = null,
            string algorithm = SecurityAlgorithms.RsaSha256)
        {
            var now = DateTime.UtcNow;
            // A fresh id per token, like a real sign-in, so two logins of one user never mint the same string.
            var claims = new Dictionary<string, object> { ["jti"] = Guid.NewGuid().ToString() };
            if (subject is not null)
            {
                claims["sub"] = subject.Value.ToString();
                claims["email"] = $"{subject.Value:N}@example.edu";
            }

            // Keycloak sends granted scopes as one space-separated `scope` claim.
            if (scopes.Length > 0)
            {
                claims["scope"] = string.Join(' ', scopes);
            }

            return Handler.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                Claims = claims,
                IssuedAt = notBefore ?? now,
                NotBefore = notBefore ?? now,
                Expires = expires ?? now.AddMinutes(5),
                SigningCredentials = new SigningCredentials(key ?? SigningKey, algorithm)
            });
        }

        private static string Encode(Dictionary<string, object> json)
        {
            return Base64UrlEncoder.Encode(System.Text.Json.JsonSerializer.Serialize(json));
        }

        private static RsaSecurityKey NewKey(string keyId)
        {
            return new RsaSecurityKey(RSA.Create(2048)) { KeyId = keyId };
        }
    }
}
