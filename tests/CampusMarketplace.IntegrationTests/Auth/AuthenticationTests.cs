using System.Net;
using System.Net.Http.Json;
using System.Text;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Auth
{
    // Authentication: is the caller who the token says? Every rejected token is checked against the same request
    // made with a valid token, so a 401 can only come from the token and not from a broken test setup.
    [Collection(ApiCollection.Name)]
    public sealed class AuthenticationTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly Guid Caller = Guid.NewGuid();

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public void Endpoints_AreDiscoveredFromTheApp()
        {
            Assert.True(Endpoints.Protected(factory).Count >= 20, "expected the protected endpoints to be discovered");
            Assert.True(Endpoints.Public(factory).Count >= 10, "expected the public endpoints to be discovered");
        }

        [Fact]
        public async Task EveryProtectedEndpoint_NoToken_Returns401WithBearerChallenge()
        {
            var client = factory.CreateAnonymousClient();
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Protected(factory))
            {
                var response = await client.SendAsync(endpoint.Request());
                if (response.StatusCode != HttpStatusCode.Unauthorized || !response.Headers.WwwAuthenticate.Any(h => h.Scheme == "Bearer"))
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        [Theory]
        [InlineData("expired")]
        [InlineData("not-yet-valid")]
        [InlineData("wrong-issuer")]
        [InlineData("wrong-audience")]
        [InlineData("bad-signature")]
        [InlineData("unsigned-alg-none")]
        [InlineData("malformed")]
        [InlineData("two-segments")]
        [InlineData("no-subject")]
        public async Task RejectedToken_Returns401WithInvalidTokenChallenge(string kind)
        {
            var response = await Post("/api/listings", Token(kind));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer" && h.Parameter!.Contains("invalid_token"));

            var control = await Post("/api/listings", TestTokenIssuer.Valid(Caller, "listings.write"));
            Assert.NotEqual(HttpStatusCode.Unauthorized, control.StatusCode);
        }

        [Theory]
        [InlineData("expired")]
        [InlineData("bad-signature")]
        [InlineData("unsigned-alg-none")]
        public async Task RejectedToken_EveryProtectedEndpoint_Returns401(string kind)
        {
            var client = factory.CreateClient(Token(kind));
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Protected(factory))
            {
                var response = await client.SendAsync(endpoint.Request());
                if (response.StatusCode != HttpStatusCode.Unauthorized)
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        [Fact]
        public async Task NonBearerScheme_Returns401()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/conversations");
            request.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("user:password")));

            var response = await factory.CreateAnonymousClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("/health")]
        [InlineData("/api/categories")]
        [InlineData("/api/categories/1")]
        [InlineData("/api/filters/options")]
        [InlineData("/api/filters/conditions")]
        [InlineData("/api/filters/campuses")]
        [InlineData("/api/filters/price-ranges")]
        [InlineData("/api/listings")]
        [InlineData("/api/search?q=calculus")]
        public async Task PublicEndpoint_NoToken_Returns200(string url)
        {
            var response = await factory.CreateAnonymousClient().GetAsync(url);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task EveryPublicEndpoint_NoToken_IsNeverChallenged()
        {
            var client = factory.CreateAnonymousClient();
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Public(factory))
            {
                var response = await client.SendAsync(endpoint.Request());
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        private Task<HttpResponseMessage> Post(string url, string token)
        {
            return factory.CreateClient(token).PostAsJsonAsync(url, new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });
        }

        private static string Token(string kind)
        {
            return kind switch
            {
                "expired" => TestTokenIssuer.Expired(Caller, "listings.write"),
                "not-yet-valid" => TestTokenIssuer.NotYetValid(Caller, "listings.write"),
                "wrong-issuer" => TestTokenIssuer.WrongIssuer(Caller, "listings.write"),
                "wrong-audience" => TestTokenIssuer.WrongAudience(Caller, "listings.write"),
                "bad-signature" => TestTokenIssuer.BadlySigned(Caller, "listings.write"),
                "unsigned-alg-none" => TestTokenIssuer.Unsigned(Caller, "listings.write"),
                "malformed" => "this-is-not-a-jwt",
                "two-segments" => string.Join('.', TestTokenIssuer.Valid(Caller, "listings.write").Split('.').Take(2)),
                "no-subject" => TestTokenIssuer.NoSubject("listings.write"),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
            };
        }
    }
}
