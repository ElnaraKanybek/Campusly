using System.Text;
using System.Text.Json;
using CampusMarketplace.Client.Services;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class AccessTokenScopesTests
    {
        private static string Base64Url(string text)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        // The signature is irrelevant here: the client only reads the scope claim for UI gating.
        private static string TokenWith(object payload)
        {
            return $"{Base64Url("""{"alg":"none","typ":"JWT"}""")}.{Base64Url(JsonSerializer.Serialize(payload))}.signature";
        }

        [Fact]
        public void Parse_SpaceSeparatedScopeClaim_ReturnsEachScope()
        {
            var scopes = AccessTokenScopes.Parse(TokenWith(new { scope = "openid users.read catalog.admin" }));

            Assert.Equal(["catalog.admin", "openid", "users.read"], scopes.Order().ToArray());
        }

        [Fact]
        public void Parse_NoScopeClaim_ReturnsEmpty()
        {
            Assert.Empty(AccessTokenScopes.Parse(TokenWith(new { sub = "abc" })));
        }

        [Theory]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("a.b")]
        public void Parse_NotAJwt_ReturnsEmptyInsteadOfThrowing(string token)
        {
            Assert.Empty(AccessTokenScopes.Parse(token));
        }

        [Fact]
        public async Task Has_TokenWithTheScope_ReturnsTrue()
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns(TokenWith(new { scope = "users.read catalog.admin" }));

            Assert.True(await new AccessTokenScopes(tokens).Has("catalog.admin"));
        }

        [Fact]
        public async Task Has_LookalikeScope_ReturnsFalse()
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns(TokenWith(new { scope = "catalog.administrator CATALOG.ADMIN" }));

            Assert.False(await new AccessTokenScopes(tokens).Has("catalog.admin"));
        }

        [Fact]
        public async Task Has_NoToken_ReturnsFalse()
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns((string?)null);

            Assert.False(await new AccessTokenScopes(tokens).Has("catalog.admin"));
        }
    }
}
