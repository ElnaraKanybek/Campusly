using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Proves each helper produces exactly the token it promises, without booting the API or a database.
    public sealed class TestTokenIssuerTests
    {
        private static readonly Guid Subject = Guid.NewGuid();
        private readonly JsonWebTokenHandler handler = new();

        [Fact]
        public async Task Valid_WithScopes_PassesValidationWithSubAndScope()
        {
            var result = await Validate(TestTokenIssuer.Valid(Subject, "listings.write", "messages.read"));

            Assert.True(result.IsValid);
            Assert.Equal(Subject.ToString(), result.Claims["sub"]);
            Assert.Equal("listings.write messages.read", result.Claims["scope"]);
        }

        [Fact]
        public async Task MissingScope_Validates_ButHasNoScopeClaim()
        {
            var result = await Validate(TestTokenIssuer.MissingScope(Subject));

            Assert.True(result.IsValid);
            Assert.False(result.Claims.ContainsKey("scope"));
        }

        [Fact]
        public async Task NoSubject_Validates_ButHasNoSubClaim()
        {
            var result = await Validate(TestTokenIssuer.NoSubject("listings.write"));

            Assert.True(result.IsValid);
            Assert.False(result.Claims.ContainsKey("sub"));
        }

        [Fact]
        public async Task Expired_FailsOnLifetime()
        {
            var result = await Validate(TestTokenIssuer.Expired(Subject, "listings.write"));

            Assert.IsType<SecurityTokenExpiredException>(result.Exception);
        }

        [Fact]
        public async Task WrongIssuer_FailsOnIssuer()
        {
            var result = await Validate(TestTokenIssuer.WrongIssuer(Subject, "listings.write"));

            Assert.IsType<SecurityTokenInvalidIssuerException>(result.Exception);
        }

        [Fact]
        public async Task WrongAudience_FailsOnAudience()
        {
            var result = await Validate(TestTokenIssuer.WrongAudience(Subject, "listings.write"));

            Assert.IsType<SecurityTokenInvalidAudienceException>(result.Exception);
        }

        [Fact]
        public async Task BadlySigned_FailsOnSignature()
        {
            var result = await Validate(TestTokenIssuer.BadlySigned(Subject, "listings.write"));

            Assert.False(result.IsValid);
            Assert.IsAssignableFrom<SecurityTokenSignatureKeyNotFoundException>(result.Exception);
        }

        private Task<TokenValidationResult> Validate(string token)
        {
            return handler.ValidateTokenAsync(token, TestTokenIssuer.ValidationParameters);
        }
    }
}
