using Microsoft.IdentityModel.Tokens;
using System.Net;

namespace CampusMarketplace.IntegrationTests
{
    [Collection(ApiCollection.Name)]
    public sealed class AuthorizationTests(CampusMarketplaceApiFactory factory) : ApiTestBase(factory)
    {
        [Theory]
        [InlineData("POST", "/api/listings")]
        [InlineData("GET", "/api/conversations")]
        [InlineData("GET", "/api/users/me")]
        [InlineData("POST", "/api/categories")]
        [InlineData("POST", "/api/inventory/7c9e6679-7425-40de-944b-e07fc1f90ae7/reserve")]
        public async Task ProtectedEndpoint_NoToken_Returns401(string method, string url)
        {
            var response = await Send(new HttpMethod(method), url);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }

        [Theory]
        [InlineData("expired")]
        [InlineData("wrong-issuer")]
        [InlineData("wrong-audience")]
        [InlineData("wrong-signature")]
        [InlineData("unsigned")]
        [InlineData("malformed")]
        [InlineData("no-subject")]
        public async Task ProtectedEndpoint_InvalidToken_Returns401(string kind)
        {
            const string scope = "users.read";
            var token = kind switch
            {
                "expired" => TestTokens.Create(scope, expires: DateTime.UtcNow.AddMinutes(-10)),
                "wrong-issuer" => TestTokens.Create(scope, issuer: "https://evil.example/realms/campusly"),
                "wrong-audience" => TestTokens.Create(scope, audience: "some-other-api"),
                "wrong-signature" => TestTokens.Create(scope, signingKey: TestTokens.ForeignKey),
                "unsigned" => TestTokens.Unsigned(scope),
                "malformed" => "not-a-jwt",
                "no-subject" => TestTokens.Create(scope, includeSubject: false),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };

            var response = await Send(HttpMethod.Get, "/api/users/me", token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task ProtectedEndpoint_ValidTokenWithoutRequiredScope_Returns403()
        {
            var seller = await SignUp();

            var response = await Send(HttpMethod.Post, "/api/listings", seller.Token("messages.read users.read"), ListingBody("Desk lamp", 10m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task ReadEndpoint_RequiredScopeGrantsAccess_DifferentScopeDoesNot()
        {
            var user = await SignUp();

            var withReadScope = await Send(HttpMethod.Get, "/api/conversations", user.Token("messages.read"));
            var withWriteScope = await Send(HttpMethod.Get, "/api/conversations", user.Token("messages.write"));

            Assert.Equal(HttpStatusCode.OK, withReadScope.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, withWriteScope.StatusCode);
        }

        [Fact]
        public async Task WriteEndpoint_RequiredScopeGrantsAccess_DifferentScopeDoesNot()
        {
            var admin = new TestUser(Guid.NewGuid().ToString());
            var body = new { name = $"Bikes {Guid.NewGuid():N}"[..20], description = "Bicycles and scooters" };

            var withAdminScope = await Send(HttpMethod.Post, "/api/categories", admin.Token("catalog.admin"), body);
            var withListingsScope = await Send(HttpMethod.Post, "/api/categories", admin.Token("listings.write"), body);

            Assert.Equal(HttpStatusCode.Created, withAdminScope.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, withListingsScope.StatusCode);
        }

        [Fact]
        public async Task ScopeMatching_IsExactNotPrefix()
        {
            var user = await SignUp();

            var response = await Send(HttpMethod.Get, "/api/conversations", user.Token("messages.readonly messages"));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Theory]
        [InlineData("/health")]
        [InlineData("/api/categories")]
        [InlineData("/api/listings")]
        [InlineData("/api/search?q=calculator")]
        [InlineData("/api/filters/options")]
        public async Task PublicEndpoint_NoToken_Returns200(string url)
        {
            var response = await Send(HttpMethod.Get, url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task CreateListing_SellerIdInBody_IsIgnoredInFavourOfTokenSubject()
        {
            var seller = await SignUp("Seller");
            var someoneElse = await SignUp("Other");
            var body = new { title = "Mini fridge", description = "", price = 50m, condition = "Good", categoryId = 1, campus = "North", sellerId = someoneElse.ProfileId };

            var response = await Send(HttpMethod.Post, "/api/listings", seller.Token("listings.write"), body);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(seller.ProfileId, (await ReadJson(response)).GetProperty("sellerId").GetGuid());
        }

        [Fact]
        public async Task UpdateListing_ByAnotherUserWithScope_Returns403()
        {
            var seller = await SignUp("Seller");
            var intruder = await SignUp("Intruder");
            var listingId = await CreateListing(seller);

            var response = await Send(HttpMethod.Put, $"/api/listings/{listingId}", intruder.Token("listings.write"), ListingBody("Hijacked", 1m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task ScopedRequest_WithoutMarketplaceProfile_Returns403WithGuidance()
        {
            var stranger = new TestUser(Guid.NewGuid().ToString());

            var response = await Send(HttpMethod.Post, "/api/listings", stranger.Token("listings.write"), ListingBody("Desk lamp", 10m));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains("POST /api/users", (await ReadJson(response)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task GetMe_ValidToken_ReturnsProfileLinkedToSubject()
        {
            var user = await SignUp();

            var response = await Send(HttpMethod.Get, "/api/users/me", user.Token("users.read"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal(user.ProfileId, body.GetProperty("id").GetGuid());
            Assert.Equal($"{user.Subject}@example.edu", body.GetProperty("email").GetString());
        }
    }
}
