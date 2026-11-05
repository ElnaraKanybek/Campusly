using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using CampusMarketplace.Client.Services;
using ClientProgram = CampusMarketplace.Client.Program;

namespace CampusMarketplace.IntegrationTests.Client
{
    // Renders the real Razor Pages against an in-memory API, signed in through a test scheme, to check what the
    // messaging screens actually show: the "Message seller" button, the inbox and the chat.
    public sealed class MessagingScreensTests
    {
        private const string TestHeader = "X-Test-Sub";
        private static readonly Guid ListingId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid SellerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid BuyerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        private static readonly Guid ConversationId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        private sealed class StubApi : HttpMessageHandler
        {
            public List<string> Calls { get; } = [];

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var path = request.RequestUri!.AbsolutePath;
                Calls.Add($"{request.Method} {path}");

                if (path == $"/api/listings/{ListingId}")
                {
                    return Task.FromResult(Json(new
                    {
                        id = ListingId,
                        title = "Calculus textbook",
                        description = "Stewart",
                        price = 45.0,
                        condition = "Good",
                        categoryId = 1,
                        sellerId = SellerId,
                        campus = "Downtown",
                        createdAt = DateTime.UtcNow,
                        updatedAt = DateTime.UtcNow
                    }));
                }

                if (path == "/api/conversations")
                {
                    return Task.FromResult(Json(new[]
                    {
                        new { id = ConversationId, listingId = ListingId, buyerId = BuyerId, sellerId = SellerId, createdAt = DateTime.UtcNow, lastMessageAt = DateTime.UtcNow, unreadCount = 2 }
                    }));
                }

                if (path == $"/api/conversations/{ConversationId}")
                {
                    return Task.FromResult(Json(new { id = ConversationId, listingId = ListingId, buyerId = BuyerId, sellerId = SellerId, createdAt = DateTime.UtcNow, lastMessageAt = DateTime.UtcNow, unreadCount = 2 }));
                }

                if (path == $"/api/conversations/{ConversationId}/messages")
                {
                    return Task.FromResult(Json(new[]
                    {
                        new { id = Guid.NewGuid(), conversationId = ConversationId, senderId = BuyerId, body = "Is this still available?", sentAt = DateTime.UtcNow, readAt = (DateTime?)null },
                        new { id = Guid.NewGuid(), conversationId = ConversationId, senderId = SellerId, body = "Yes, it is.", sentAt = DateTime.UtcNow, readAt = (DateTime?)null }
                    }));
                }

                if (path == $"/api/conversations/{ConversationId}/read")
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            private static HttpResponseMessage Json(object body)
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json") };
            }
        }

        // Signs a request in as whoever the X-Test-Sub header names, with the same `sub` claim the real token carries.
        private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var sub = Request.Headers[TestHeader].ToString();
                var identity = new ClaimsIdentity([new Claim("sub", sub), new Claim("email", "test@example.edu")], "Test");
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
            }
        }

        private sealed class ClientFactory(StubApi api) : WebApplicationFactory<ClientProgram>
        {
            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Development");
                builder.ConfigureServices(services =>
                {
                    services.AddHttpClient<ApiClient>().ConfigurePrimaryHttpMessageHandler(() => api);

                    services.AddAuthentication()
                        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { })
                        .AddPolicyScheme("Smart", "Smart", options =>
                        {
                            options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey(TestHeader)
                                ? "Test"
                                : CookieAuthenticationDefaults.AuthenticationScheme;
                        });
                    services.PostConfigure<AuthenticationOptions>(options => options.DefaultAuthenticateScheme = "Smart");

                    services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                    {
                        var configuration = new OpenIdConnectConfiguration
                        {
                            Issuer = "https://idp.test/realms/campusly",
                            AuthorizationEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/auth",
                            EndSessionEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/logout",
                            TokenEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/token"
                        };
                        options.Configuration = configuration;
                        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                    });
                });
            }
        }

        private static HttpClient As(WebApplicationFactory<ClientProgram> factory, Guid? user)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            if (user is not null)
            {
                client.DefaultRequestHeaders.Add(TestHeader, user.Value.ToString());
            }

            return client;
        }

        // ----- "Message seller" on listing detail -----

        [Fact]
        public async Task ListingDetail_SignedOut_OffersSignInInsteadOfTheButton()
        {
            using var factory = new ClientFactory(new StubApi());

            var html = await (await As(factory, null).GetAsync($"/listings/{ListingId}")).Content.ReadAsStringAsync();

            Assert.Contains("to message the seller", html);
            Assert.DoesNotContain("Message seller</button>", html);
        }

        [Fact]
        public async Task ListingDetail_SignedInBuyer_ShowsTheButtonThatPostsOnlyTheListingId()
        {
            using var factory = new ClientFactory(new StubApi());

            var html = await (await As(factory, BuyerId).GetAsync($"/listings/{ListingId}")).Content.ReadAsStringAsync();

            Assert.Contains("Message seller</button>", html);
            Assert.Contains("action=\"/conversations/start\"", html);
            Assert.Contains($"name=\"listingId\" value=\"{ListingId}\"", html);
            Assert.DoesNotContain("buyerId", html, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task ListingDetail_SignedInSeller_DoesNotSeeTheButtonOnTheirOwnListing()
        {
            using var factory = new ClientFactory(new StubApi());

            var html = await (await As(factory, SellerId).GetAsync($"/listings/{ListingId}")).Content.ReadAsStringAsync();

            Assert.Contains("Calculus textbook", html);
            Assert.DoesNotContain("Message seller</button>", html);
            Assert.DoesNotContain("to message the seller", html);
        }

        // ----- inbox and chat -----

        [Fact]
        public async Task Inbox_SignedIn_ListsTheConversationWithItsTitleAndUnreadBadge()
        {
            using var factory = new ClientFactory(new StubApi());

            var response = await As(factory, BuyerId).GetAsync("/inbox");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Calculus textbook", html);
            Assert.Contains("You are buying", html);
            Assert.Contains("badge unread", html);
            Assert.Contains($"/conversations/{ConversationId}", html);
        }

        [Fact]
        public async Task Inbox_SignedOut_RedirectsToTheIdentityProvider()
        {
            using var factory = new ClientFactory(new StubApi());

            var response = await As(factory, null).GetAsync("/inbox");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("https://idp.test/", response.Headers.Location!.ToString());
        }

        [Fact]
        public async Task Chat_SignedInParticipant_ShowsMessagesAndMarksTheConversationRead()
        {
            var api = new StubApi();
            using var factory = new ClientFactory(api);

            var response = await As(factory, BuyerId).GetAsync($"/conversations/{ConversationId}");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Is this still available?", html);
            Assert.Contains("Yes, it is.", html);
            Assert.Contains("maxlength=\"2000\"", html);
            Assert.Contains($"POST /api/conversations/{ConversationId}/read", api.Calls);
        }

        [Fact]
        public async Task Chat_UnknownConversation_ShowsNotFound()
        {
            using var factory = new ClientFactory(new StubApi());

            var response = await As(factory, BuyerId).GetAsync($"/conversations/{Guid.NewGuid()}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("not found", await response.Content.ReadAsStringAsync());
        }
    }
}
