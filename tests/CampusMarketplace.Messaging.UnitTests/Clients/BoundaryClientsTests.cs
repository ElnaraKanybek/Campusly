using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Contracts.Common;
using CampusMarketplace.Contracts.Listings;
using CampusMarketplace.Messaging.Api.Clients;
using CampusMarketplace.Messaging.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Messaging.UnitTests.Clients
{
    public class BoundaryClientsTests
    {
        [Fact]
        public async Task CatalogClient_GetUser_200_ReturnsSummaryContract()
        {
            var id = Guid.NewGuid();
            var expected = new UserSummaryContractDto(id, "Alex", "Buyer", "North");
            var client = new CatalogHttpClient(CreateHttp(_ => JsonResponse(HttpStatusCode.OK, expected)));

            var result = await client.GetUser(id);

            Assert.Equal(expected, result);
        }

        [Fact]
        public async Task CatalogClient_GetUser_404_ReturnsNull()
        {
            var client = new CatalogHttpClient(CreateHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));

            Assert.Null(await client.GetUser(Guid.NewGuid()));
        }

        [Fact]
        public async Task CatalogClient_GetUser_401_ThrowsUnauthorized()
        {
            var client = new CatalogHttpClient(CreateHttp(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => client.GetUser(Guid.NewGuid()));
        }

        [Fact]
        public async Task CatalogClient_GetUser_403_ThrowsForbidden()
        {
            var client = new CatalogHttpClient(CreateHttp(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));

            await Assert.ThrowsAsync<ForbiddenException>(() => client.GetUser(Guid.NewGuid()));
        }

        [Fact]
        public async Task CatalogClient_GetUser_Outage_ThrowsDependencyUnavailable()
        {
            var client = new CatalogHttpClient(CreateHttp(_ => throw new HttpRequestException("Down")));

            await Assert.ThrowsAsync<DependencyUnavailableException>(() => client.GetUser(Guid.NewGuid()));
        }

        [Fact]
        public async Task ListingsClient_GetListing_200_ReturnsListingContract()
        {
            var now = DateTime.UtcNow;
            var expected = new ListingContractDto(Guid.NewGuid(), "Desk lamp", "LED", 25m, "Good", 1, Guid.NewGuid(), "North", now, now);
            var client = new ListingsHttpClient(CreateHttp(_ => JsonResponse(HttpStatusCode.OK, expected)));

            var result = await client.GetListing(expected.Id);

            Assert.Equal(expected.Id, result!.Id);
            Assert.Equal(expected.SellerId, result.SellerId);
        }

        [Fact]
        public async Task ListingsClient_GetListing_404_ReturnsNull()
        {
            var client = new ListingsHttpClient(CreateHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));

            Assert.Null(await client.GetListing(Guid.NewGuid()));
        }

        [Fact]
        public async Task ListingsClient_GetListing_503_ThrowsDependencyUnavailable()
        {
            var client = new ListingsHttpClient(CreateHttp(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

            await Assert.ThrowsAsync<DependencyUnavailableException>(() => client.GetListing(Guid.NewGuid()));
        }

        [Fact]
        public async Task ForwardBearerTokenHandler_IgnoresNonBearerSchemes()
        {
            string? capturedAuth = null;
            var context = new DefaultHttpContext();
            context.Request.Headers.Authorization = "Basic abc123";
            var accessor = new HttpContextAccessor { HttpContext = context };

            var handler = new ForwardBearerTokenHandler(accessor)
            {
                InnerHandler = new StubHandler(req =>
                {
                    capturedAuth = req.Headers.Authorization?.ToString();
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                })
            };

            var client = new CatalogHttpClient(new HttpClient(handler) { BaseAddress = new Uri("http://catalog.local/") });
            await client.GetUser(Guid.NewGuid());

            Assert.Null(capturedAuth);
        }

        [Fact]
        public void SharedContracts_RoundTripWithWebJsonOptions()
        {
            var health = new HealthResponseDto("messaging", "Healthy", "Up", new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc));
            var json = JsonSerializer.Serialize(health, JsonSerializerOptions.Web);
            var restored = JsonSerializer.Deserialize<HealthResponseDto>(json, JsonSerializerOptions.Web);

            Assert.Equal(health, restored);
        }

        private static HttpClient CreateHttp(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            return new HttpClient(new StubHandler(responder)) { BaseAddress = new Uri("http://service.local/") };
        }

        private static HttpResponseMessage JsonResponse<T>(HttpStatusCode status, T payload)
        {
            return new HttpResponseMessage(status) { Content = JsonContent.Create(payload) };
        }

        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(responder(request));
            }
        }
    }
}
