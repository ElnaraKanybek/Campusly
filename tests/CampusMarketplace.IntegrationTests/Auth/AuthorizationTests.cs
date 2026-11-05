using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Auth
{
    // Authorization: what may an authenticated caller do? The scope matrix is generated from the app's own
    // endpoints, and the identity tests prove the acting user can only ever come from the token.
    [Collection(ApiCollection.Name)]
    public sealed class AuthorizationTests(CampusApiFactory factory) : IAsyncLifetime
    {
        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task EveryProtectedEndpoint_RequiredScope_IsNotRejected()
        {
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Protected(factory))
            {
                var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), endpoint.Policy!));
                var response = await client.SendAsync(endpoint.Request());
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden || (int)response.StatusCode >= 500)
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        [Fact]
        public async Task EveryProtectedEndpoint_TokenWithoutAnyScope_Returns403()
        {
            var client = factory.CreateClient(TestTokenIssuer.MissingScope(Guid.NewGuid()));
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Protected(factory))
            {
                var response = await client.SendAsync(endpoint.Request());
                if (response.StatusCode != HttpStatusCode.Forbidden)
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        [Fact]
        public async Task EveryProtectedEndpoint_TokenWithEveryOtherScope_Returns403()
        {
            var failures = new List<string>();

            foreach (var endpoint in Endpoints.Protected(factory))
            {
                var others = Scopes.All.Where(scope => scope != endpoint.Policy).ToArray();
                var response = await factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), others)).SendAsync(endpoint.Request());
                if (response.StatusCode != HttpStatusCode.Forbidden)
                {
                    failures.Add($"{endpoint} -> {(int)response.StatusCode}");
                }
            }

            Assert.Empty(failures);
        }

        [Theory]
        [InlineData("listings")]
        [InlineData("listings.writer")]
        [InlineData("listings.write.extra")]
        [InlineData("LISTINGS.WRITE")]
        [InlineData("xlistings.write")]
        public async Task LookalikeScope_DoesNotGrantAccess(string scope)
        {
            var response = await factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), scope))
                .PostAsJsonAsync("/api/listings", new { });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task ScopeAmongSeveral_IsHonoured()
        {
            var response = await factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "openid", "users.read", "listings.write", "messages.read"))
                .PostAsJsonAsync("/api/listings", new { });

            Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task CreateProfile_ActingUserIsTheTokenSubject_NotAnIdSentByTheCaller()
        {
            var caller = Guid.NewGuid();
            var victim = Guid.NewGuid();

            var response = await Send(HttpMethod.Post, $"/api/users?id={victim}&userId={victim}", TestTokenIssuer.Valid(caller, "users.write"), victim, new
            {
                id = victim,
                userId = victim,
                email = "victim@example.edu",
                firstName = "Riley",
                lastName = "Park",
                campus = "Downtown"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(caller, body.GetProperty("id").GetGuid());
            Assert.Equal($"{caller:N}@example.edu", body.GetProperty("email").GetString());
        }

        [Fact]
        public async Task CreateListing_SellerIsTheTokenSubject_NotAnIdSentByTheCaller()
        {
            var seller = Guid.NewGuid();
            var victim = Guid.NewGuid();
            await CreateProfile(seller);

            var response = await Send(HttpMethod.Post, $"/api/listings?sellerId={victim}", TestTokenIssuer.Valid(seller, "listings.write"), victim, new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown",
                sellerId = victim,
                userId = victim
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(seller, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sellerId").GetGuid());
        }

        [Fact]
        public async Task Reserve_ReservedByIsTheTokenSubject_NotAnIdSentByTheCaller()
        {
            var seller = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            var victim = Guid.NewGuid();
            await CreateProfile(seller);
            await CreateProfile(buyer);
            var listingId = await CreateListing(seller);

            var response = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/reserve?userId={victim}", TestTokenIssuer.Valid(buyer, "inventory.write"), victim, new
            {
                holdHours = 24,
                userId = victim,
                reservedByUserId = victim
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(buyer, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reservedByUserId").GetGuid());
        }

        [Fact]
        public async Task Sell_BuyerCannotSellAsTheSellerByNamingThem()
        {
            var seller = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            await CreateProfile(seller);
            await CreateProfile(buyer);
            var listingId = await CreateListing(seller);

            var response = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/sell?userId={seller}", TestTokenIssuer.Valid(buyer, "inventory.write"), seller, new { userId = seller, sellerId = seller });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task StartConversation_BuyerIsTheTokenSubject_NotAnIdSentByTheCaller()
        {
            var seller = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            var victim = Guid.NewGuid();
            await CreateProfile(seller);
            await CreateProfile(buyer);
            var listingId = await CreateListing(seller);

            var response = await Send(HttpMethod.Post, $"/api/conversations?buyerId={victim}", TestTokenIssuer.Valid(buyer, "messages.write"), victim, new
            {
                listingId,
                initialMessage = "Is this still available?",
                buyerId = victim,
                senderId = victim
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(buyer, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("buyerId").GetGuid());
        }

        [Fact]
        public async Task Conversations_AStrangerCannotSeeSomeoneElsesConversation()
        {
            var seller = Guid.NewGuid();
            var buyer = Guid.NewGuid();
            var stranger = Guid.NewGuid();
            await CreateProfile(seller);
            await CreateProfile(buyer);
            await CreateProfile(stranger);
            var listingId = await CreateListing(seller);
            var started = await Send(HttpMethod.Post, "/api/conversations", TestTokenIssuer.Valid(buyer, "messages.write"), null, new { listingId, initialMessage = "Hello" });
            Assert.Equal(HttpStatusCode.Created, started.StatusCode);
            var conversationId = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            var strangerClient = factory.CreateClient(TestTokenIssuer.Valid(stranger, "messages.read"));

            var list = await strangerClient.GetFromJsonAsync<JsonElement>("/api/conversations");
            var detail = await strangerClient.GetAsync($"/api/conversations/{conversationId}");

            Assert.Equal(0, list.GetArrayLength());
            Assert.NotEqual(HttpStatusCode.OK, detail.StatusCode);
        }

        // Also puts the other user's id in headers: nothing in the API may read an acting user from anywhere but the token.
        private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, Guid? decoy, object? body)
        {
            var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Authorization = new("Bearer", token);
            if (decoy is not null)
            {
                request.Headers.Add("X-User-Id", decoy.ToString());
                request.Headers.Add("X-Test-User", decoy.ToString());
            }

            return factory.CreateAnonymousClient().SendAsync(request);
        }

        private async Task CreateProfile(Guid subject)
        {
            var response = await Send(HttpMethod.Post, "/api/users", TestTokenIssuer.Valid(subject, "users.write"), null, new { firstName = "Test", lastName = "User", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        private async Task<Guid> CreateListing(Guid seller)
        {
            var response = await Send(HttpMethod.Post, "/api/listings", TestTokenIssuer.Valid(seller, "listings.write"), null, new
            {
                title = "TI-84 Plus calculator",
                description = "Works perfectly, new batteries.",
                price = 60m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
    }
}
