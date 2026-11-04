using System.Net;
using System.Security.Claims;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests
{
    [Collection(ApiCollection.Name)]
    public sealed class AuthenticationTests(CampusApiFactory factory)
    {
        private readonly HttpClient client = factory.CreateClient();

        [Fact]
        public async Task ProtectedEndpoint_NoToken_Returns401WithBearerChallenge()
        {
            var response = await client.GetAsync("/api/conversations");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }

        [Fact]
        public async Task ProtectedEndpoint_InvalidToken_Returns401()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/conversations");
            request.Headers.Authorization = new("Bearer", "not-a-jwt");

            var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Health_NoToken_IsAnonymous()
        {
            var response = await client.GetAsync("/health");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [MemberData(nameof(AllScopes))]
        public async Task ScopePolicy_TokenWithScope_Succeeds(string scope)
        {
            var result = await Authorize(Caller($"openid email {scope}"), scope);

            Assert.True(result.Succeeded);
        }

        [Theory]
        [MemberData(nameof(AllScopes))]
        public async Task ScopePolicy_TokenWithoutScope_Fails(string scope)
        {
            var otherScopes = string.Join(' ', Scopes.All.Where(other => other != scope));

            var result = await Authorize(Caller($"openid {otherScopes}"), scope);

            Assert.False(result.Succeeded);
        }

        [Fact]
        public async Task ScopePolicy_Anonymous_Fails()
        {
            var result = await Authorize(new ClaimsPrincipal(new ClaimsIdentity()), Scopes.ListingsWrite);

            Assert.False(result.Succeeded);
        }

        [Fact]
        public async Task FallbackPolicy_RequiresAuthenticatedUser()
        {
            var policyProvider = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();

            var fallback = await policyProvider.GetFallbackPolicyAsync();

            Assert.NotNull(fallback);
            Assert.Contains(fallback.Requirements, requirement => requirement is DenyAnonymousAuthorizationRequirement);
        }

        [Theory]
        [InlineData("", "campusly-api")]
        [InlineData("http://localhost:8080/realms/campusly", "")]
        [InlineData(null, null)]
        public void AddCampuslyAuthentication_MissingAuthorityOrAudience_Throws(string? authority, string? audience)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Authority"] = authority,
                    ["Authentication:Audience"] = audience
                })
                .Build();

            var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddCampuslyAuthentication(configuration));

            Assert.Contains("Authentication:Authority", exception.Message);
        }

        public static TheoryData<string> AllScopes()
        {
            var data = new TheoryData<string>();
            foreach (var scope in Scopes.All)
            {
                data.Add(scope);
            }

            return data;
        }

        private Task<AuthorizationResult> Authorize(ClaimsPrincipal user, string policy)
        {
            using var scope = factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(user, policy);
        }

        private static ClaimsPrincipal Caller(string scopeClaim)
        {
            var claims = new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim(Scopes.ClaimType, scopeClaim) };
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        }
    }
}
