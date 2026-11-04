using System.Net;
using System.Net.Http.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Auth
{
    // Sample auth tests for #9 to build on. Each 401 test also proves the matching valid token gets past
    // authentication, so a 401 can't come from the test issuer being unwired.
    [Collection(ApiCollection.Name)]
    public sealed class TokenValidationTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private const string PendingScopePolicies = "Enable when #7 applies [Authorize(Policy = ...)] to the controllers";
        private static readonly Guid Seller = Guid.NewGuid();

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task PublicEndpoint_NoToken_Returns200()
        {
            var response = await factory.CreateAnonymousClient().GetAsync("/api/filters/options");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task ProtectedEndpoint_NoToken_Returns401WithBearerChallenge()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/listings", ListingBody());

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
        }

        [Fact]
        public async Task ProtectedEndpoint_ExpiredToken_Returns401()
        {
            await AssertStatus(TestTokenIssuer.Expired(Seller, "listings.write"), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task ProtectedEndpoint_WrongIssuer_Returns401()
        {
            await AssertStatus(TestTokenIssuer.WrongIssuer(Seller, "listings.write"), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task ProtectedEndpoint_WrongAudience_Returns401()
        {
            await AssertStatus(TestTokenIssuer.WrongAudience(Seller, "listings.write"), HttpStatusCode.Unauthorized);
        }

        [Fact(Skip = PendingScopePolicies)]
        public async Task ProtectedEndpoint_MissingScope_Returns403()
        {
            await AssertStatus(TestTokenIssuer.MissingScope(Seller), HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task ProtectedEndpoint_RequiredScope_Returns2xx()
        {
            var create = await factory.CreateClient(TestTokenIssuer.Valid(Seller, "users.write"))
                .PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);

            var response = await factory.CreateClient(TestTokenIssuer.Valid(Seller, "listings.write"))
                .PostAsJsonAsync("/api/listings", ListingBody());

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        private async Task AssertStatus(string token, HttpStatusCode expected)
        {
            var response = await factory.CreateClient(token).PostAsJsonAsync("/api/listings", ListingBody());
            Assert.Equal(expected, response.StatusCode);

            if (expected == HttpStatusCode.Unauthorized)
            {
                var control = await factory.CreateClient(TestTokenIssuer.Valid(Seller, "listings.write")).PostAsJsonAsync("/api/listings", ListingBody());
                Assert.NotEqual(HttpStatusCode.Unauthorized, control.StatusCode);
            }
        }

        private static object ListingBody()
        {
            return new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            };
        }
    }
}
