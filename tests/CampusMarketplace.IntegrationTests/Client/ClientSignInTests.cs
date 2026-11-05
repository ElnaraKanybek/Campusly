using System.Net;
using System.Text.Json;
using System.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using ClientProgram = CampusMarketplace.Client.Program;

namespace CampusMarketplace.IntegrationTests.Client
{
    // The Razor Pages client as configured: authorization code + PKCE as a public client, no secret, the scopes the
    // screens need, and a realm that actually accepts this client's redirect URIs.
    public sealed class ClientSignInTests
    {
        private const string AuthorizationEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/auth";
        private const string EndSessionEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/logout";

        private static readonly Guid KnownListingId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        // The pages under test call the API; answering from memory keeps these tests independent of a running API.
        private sealed class StubApiHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path.StartsWith("/api/categories", StringComparison.Ordinal))
                {
                    return Task.FromResult(Json("[]"));
                }

                if (path == $"/api/listings/{KnownListingId}")
                {
                    return Task.FromResult(Json(JsonSerializer.Serialize(new
                    {
                        id = KnownListingId,
                        title = "Calculus textbook",
                        description = "Stewart",
                        price = 45.0,
                        condition = "Good",
                        categoryId = 1,
                        sellerId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                        campus = "Downtown",
                        createdAt = DateTime.UtcNow,
                        updatedAt = DateTime.UtcNow
                    })));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            private static HttpResponseMessage Json(string body)
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
            }
        }

        private static readonly string[] ExpectedScopes =
        [
            "openid", "profile", "email",
            "users.read", "users.write", "listings.write", "inventory.write", "messages.read", "messages.write"
        ];

        private sealed class ClientFactory(string environment = "Development", Dictionary<string, string?>? settings = null) : WebApplicationFactory<ClientProgram>
        {
            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment(environment);
                foreach (var (key, value) in settings ?? [])
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureServices(services =>
                {
                    services.AddHttpClient<ApiClient>().ConfigurePrimaryHttpMessageHandler(() => new StubApiHandler());

                    // A static configuration stops the OpenID Connect handler fetching discovery metadata over the network.
                    services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                    {
                        var configuration = new OpenIdConnectConfiguration
                        {
                            Issuer = "https://idp.test/realms/campusly",
                            AuthorizationEndpoint = AuthorizationEndpoint,
                            EndSessionEndpoint = EndSessionEndpoint,
                            TokenEndpoint = "https://idp.test/realms/campusly/protocol/openid-connect/token"
                        };
                        options.Configuration = configuration;
                        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                    });
                });
            }
        }

        private static HttpClient NoRedirects(WebApplicationFactory<ClientProgram> factory)
        {
            return factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        }

        // ----- how the sign-in is built -----

        [Fact]
        public void OpenIdConnect_IsAuthorizationCodeWithPkce_AsAPublicClientWithNoSecret()
        {
            using var factory = new ClientFactory();
            var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);

            Assert.Equal("code", options.ResponseType);
            Assert.True(options.UsePkce);
            Assert.Equal("campusly-client", options.ClientId);
            Assert.True(string.IsNullOrEmpty(options.ClientSecret));
            Assert.True(options.SaveTokens);
            Assert.False(options.MapInboundClaims);
        }

        [Fact]
        public void OpenIdConnect_RequestsOnlyTheScopesTheScreensNeed()
        {
            using var factory = new ClientFactory();
            var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);

            Assert.Equal(ExpectedScopes.Order(), options.Scope.Order());
            Assert.DoesNotContain("catalog.admin", options.Scope);
            Assert.DoesNotContain("offline_access", options.Scope);
        }

        [Fact]
        public async Task SignIn_RedirectsToTheAuthorizationEndpointWithAS256Challenge()
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync("/signin");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var location = response.Headers.Location!;
            Assert.StartsWith(AuthorizationEndpoint, location.AbsoluteUri);
            var query = HttpUtility.ParseQueryString(location.Query);
            Assert.Equal("code", query["response_type"]);
            Assert.Equal("campusly-client", query["client_id"]);
            Assert.Equal("S256", query["code_challenge_method"]);
            Assert.False(string.IsNullOrEmpty(query["code_challenge"]));
            Assert.False(string.IsNullOrEmpty(query["state"]));
            Assert.False(string.IsNullOrEmpty(query["nonce"]));
            Assert.EndsWith("/signin-oidc", query["redirect_uri"]);
            Assert.Null(query["client_secret"]);
            Assert.Null(query["password"]);
            foreach (var scope in ExpectedScopes)
            {
                Assert.Contains(scope, query["scope"]!.Split(' '));
            }
        }

        [Fact]
        public async Task SignIn_EachAttemptGetsItsOwnChallengeAndState()
        {
            using var factory = new ClientFactory();
            var client = NoRedirects(factory);

            var first = HttpUtility.ParseQueryString((await client.GetAsync("/signin")).Headers.Location!.Query);
            var second = HttpUtility.ParseQueryString((await client.GetAsync("/signin")).Headers.Location!.Query);

            Assert.NotEqual(first["code_challenge"], second["code_challenge"]);
            Assert.NotEqual(first["state"], second["state"]);
            Assert.NotEqual(first["nonce"], second["nonce"]);
        }

        [Fact]
        public async Task SignOut_GoesToTheProvidersEndSessionEndpointAndBackToTheClient()
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync("/signout");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var location = response.Headers.Location!;
            Assert.StartsWith(EndSessionEndpoint, location.AbsoluteUri);
            var query = HttpUtility.ParseQueryString(location.Query);
            Assert.EndsWith("/signout-callback-oidc", query["post_logout_redirect_uri"]);
        }

        // ----- which pages need a sign-in -----

        [Theory]
        [InlineData("/my-listings")]
        [InlineData("/inbox")]
        [InlineData("/profile")]
        [InlineData("/profile/create")]
        [InlineData("/signed-in")]
        public async Task SignedInPages_Anonymous_AreSentToSignIn(string path)
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync(path);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith(AuthorizationEndpoint, response.Headers.Location!.AbsoluteUri);
        }

        [Fact]
        public async Task ScriptRequest_WithoutASignIn_Gets401JsonInsteadOfTheLoginRedirect()
        {
            using var factory = new ClientFactory();
            var listingId = Guid.NewGuid();
            var request = new HttpRequestMessage(HttpMethod.Post, $"/listings/{listingId}/edit?handler=Reorder");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");

            var response = await NoRedirects(factory).SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal($"/signin?returnUrl={Uri.EscapeDataString($"/listings/{listingId}/edit")}", body.RootElement.GetProperty("signInUrl").GetString());
        }

        [Fact]
        public async Task NormalRequest_WithoutASignIn_StillRedirectsToTheProvider()
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync($"/listings/{Guid.NewGuid()}/edit");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith(AuthorizationEndpoint, response.Headers.Location!.AbsoluteUri);
        }

        [Theory]
        [InlineData("/")]
        [InlineData("/search")]
        public async Task PublicPages_Anonymous_Return200(string path)
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync(path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task ListingDetail_Anonymous_ExistingListing_Returns200()
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync($"/listings/{KnownListingId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Calculus textbook", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task ListingDetail_Anonymous_UnknownListing_Returns404()
        {
            using var factory = new ClientFactory();

            var response = await NoRedirects(factory).GetAsync($"/listings/{Guid.NewGuid()}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // ----- cookie and configuration -----

        [Fact]
        public void AuthCookie_InDevelopment_IsHttpOnlyAndLax()
        {
            using var factory = new ClientFactory("Development");
            var cookie = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);

            Assert.True(cookie.Cookie.HttpOnly);
            Assert.Equal(SameSiteMode.Lax, cookie.Cookie.SameSite);
            Assert.Equal(CookieSecurePolicy.SameAsRequest, cookie.Cookie.SecurePolicy);
            Assert.Equal(TimeSpan.FromHours(8), cookie.ExpireTimeSpan);
        }

        [Fact]
        public void AuthCookie_OutsideDevelopment_IsAlwaysSecure()
        {
            using var factory = new ClientFactory("Production", new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.example", ["Auth:Authority"] = "https://idp.example/realms/campusly" });
            var cookie = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);

            Assert.True(cookie.Cookie.HttpOnly);
            Assert.Equal(CookieSecurePolicy.Always, cookie.Cookie.SecurePolicy);
        }

        [Theory]
        [InlineData("Auth:Authority")]
        [InlineData("Api:BaseUrl")]
        [InlineData("Auth:ClientId")]
        public void Client_WithoutRequiredConfiguration_RefusesToStart(string missing)
        {
            using var factory = new ClientFactory("Development", new Dictionary<string, string?> { [missing] = "" });

            var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

            Assert.Contains(missing, exception.ToString());
        }

        [Fact]
        public void ClientSource_ContainsNoSecretAndNoPasswordField()
        {
            var root = Path.Combine(RepositoryRoot(), "src", "CampusMarketplace.Client");
            var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .Where(path => path.EndsWith(".cs") || path.EndsWith(".cshtml") || path.EndsWith(".json") || path.EndsWith(".js"))
                .ToList();

            var offenders = files.Where(path =>
            {
                var text = File.ReadAllText(path);
                return text.Contains("ClientSecret", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("client_secret", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("type=\"password\"", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("localStorage", StringComparison.OrdinalIgnoreCase);
            }).Select(path => Path.GetRelativePath(root, path)).ToList();

            Assert.NotEmpty(files);
            Assert.Empty(offenders);
        }

        // ----- the realm has to accept this client -----

        [Fact]
        public void Realm_RegistersTheClientAsAPublicPkceClientWithoutPasswordOrImplicitFlows()
        {
            var client = RealmClient();

            Assert.True(client.GetProperty("publicClient").GetBoolean());
            Assert.True(client.GetProperty("standardFlowEnabled").GetBoolean());
            Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
            Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
            Assert.Equal("S256", client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString());
        }

        [Theory]
        [InlineData("http://localhost:5100")]
        [InlineData("https://localhost:7100")]
        public void Realm_AcceptsTheClientsSignInAndSignOutCallbacks_ForEveryAddressItRunsOn(string origin)
        {
            var client = RealmClient();
            var redirectUris = client.GetProperty("redirectUris").EnumerateArray().Select(uri => uri.GetString()).ToList();
            var webOrigins = client.GetProperty("webOrigins").EnumerateArray().Select(uri => uri.GetString()).ToList();

            Assert.Contains($"{origin}/signin-oidc", redirectUris);
            Assert.Contains($"{origin}/signout-callback-oidc", redirectUris);
            Assert.Contains(origin, webOrigins);
        }

        [Fact]
        public void Realm_AddressesMatchWhatTheClientActuallyListensOn()
        {
            var launch = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "CampusMarketplace.Client", "Properties", "launchSettings.json")));
            var addresses = launch.RootElement.GetProperty("profiles").EnumerateObject()
                .Select(profile => profile.Value.TryGetProperty("applicationUrl", out var url) ? url.GetString() : null)
                .Where(url => url is not null)
                .SelectMany(url => url!.Split(';'))
                .ToList();
            var redirectUris = RealmClient().GetProperty("redirectUris").EnumerateArray().Select(uri => uri.GetString()).ToList();

            Assert.NotEmpty(addresses);
            foreach (var address in addresses)
            {
                Assert.Contains($"{address.TrimEnd('/')}/signin-oidc", redirectUris);
            }
        }

        [Fact]
        public void Realm_OffersTheClientEveryScopeItRequests_AndNothingAdministrative()
        {
            var client = RealmClient();
            var offered = client.GetProperty("optionalClientScopes").EnumerateArray().Select(scope => scope.GetString()!).ToList();
            var requested = ExpectedScopes.Where(scope => scope.Contains('.')).ToList();

            foreach (var scope in requested)
            {
                Assert.Contains(scope, offered);
            }

            Assert.DoesNotContain("catalog.admin", offered);
        }

        [Fact]
        public void ClientConfiguration_ListsExactlyTheScopesTheTestsExpect()
        {
            var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "CampusMarketplace.Client", "appsettings.json")));
            var configured = settings.RootElement.GetProperty("Auth").GetProperty("Scopes").EnumerateArray().Select(scope => scope.GetString()!).ToList();

            Assert.Equal(ExpectedScopes.Where(scope => scope.Contains('.')).Order(), configured.Order());
        }

        private static JsonElement RealmClient()
        {
            var realm = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "deploy", "keycloak", "campusly-realm.json")));
            return realm.RootElement.GetProperty("clients").EnumerateArray().Single(client => client.GetProperty("clientId").GetString() == "campusly-client").Clone();
        }

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CampusMarketplace.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Could not find the repository root (CampusMarketplace.sln).");
        }
    }
}
