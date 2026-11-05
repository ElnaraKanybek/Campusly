using System.Net;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    [Collection(ApiCollection.Name)]
    public sealed class CorsTests(CampusApiFactory factory)
    {
        private static HttpRequestMessage Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/categories");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");
            return request;
        }

        [Fact]
        public async Task Preflight_ConfiguredClientOrigin_IsAllowed()
        {
            var response = await factory.CreateAnonymousClient().SendAsync(Preflight("http://localhost:5100"));

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal("http://localhost:5100", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        }

        [Fact]
        public async Task Preflight_UnconfiguredOrigin_GetsNoAllowOriginHeader()
        {
            var response = await factory.CreateAnonymousClient().SendAsync(Preflight("https://evil.example"));

            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        }

        [Fact]
        public async Task ActualRequest_UnconfiguredOrigin_GetsNoAllowOriginHeader()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
            request.Headers.Add("Origin", "https://evil.example");

            var response = await factory.CreateAnonymousClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        }
    }
}
