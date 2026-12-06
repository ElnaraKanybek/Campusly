using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Listings.Api.Clients;
using CampusMarketplace.Listings.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace CampusMarketplace.Listings.UnitTests.Clients
{
    public class CatalogHttpClientTests
    {
        [Fact]
        public async Task GetCategory_200_ReturnsCategoryContract()
        {
            var expected = new CategoryContractDto(3, "Textbooks", "textbooks", "Books", true);
            var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, expected));

            var result = await client.GetCategory(3);

            Assert.Equal(expected, result);
        }

        [Fact]
        public async Task GetCategory_404_ReturnsNull()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

            Assert.Null(await client.GetCategory(99));
        }

        [Fact]
        public async Task GetCategory_500_ThrowsDependencyUnavailable()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

            await Assert.ThrowsAsync<DependencyUnavailableException>(() => client.GetCategory(1));
        }

        [Fact]
        public async Task GetCategory_NetworkFailure_ThrowsDependencyUnavailable()
        {
            var client = CreateClient(_ => throw new HttpRequestException("Connection refused"));

            await Assert.ThrowsAsync<DependencyUnavailableException>(() => client.GetCategory(1));
        }

        [Fact]
        public async Task RequireCurrentUser_200_ReturnsUserContract()
        {
            var expected = new UserContractDto(Guid.NewGuid(), "a@b.edu", "Ada", "Lovelace", "North", null, null, true, DateTime.UtcNow, false);
            var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, expected));

            var result = await client.RequireCurrentUser();

            Assert.Equal(expected.Id, result.Id);
            Assert.Equal(expected.Email, result.Email);
        }

        [Fact]
        public async Task RequireCurrentUser_404_ThrowsNotFound()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

            await Assert.ThrowsAsync<NotFoundException>(() => client.RequireCurrentUser());
        }

        [Fact]
        public async Task RequireCurrentUser_401_ThrowsUnauthorized()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => client.RequireCurrentUser());
        }

        [Fact]
        public async Task RequireCurrentUser_403_ThrowsForbidden()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

            await Assert.ThrowsAsync<ForbiddenException>(() => client.RequireCurrentUser());
        }

        [Fact]
        public async Task ValidateFilters_200_DeserializesNormalizedResult()
        {
            var normalized = new FilterValidationRequestDto(10m, 100m, "Good", 2, "North");
            var expected = new FilterValidationResultDto(true, [], normalized);
            var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, expected));

            var result = await client.ValidateFilters(new FilterValidationRequestDto(10m, 100m, "good", 2, "north"));

            Assert.True(result.IsValid);
            Assert.Equal("Good", result.Normalized!.Condition);
            Assert.Equal("North", result.Normalized.Campus);
        }

        [Fact]
        public async Task ValidateFilters_MalformedJson_ThrowsDependencyUnavailable()
        {
            var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{not-json", Encoding.UTF8, "application/json")
            });

            await Assert.ThrowsAsync<DependencyUnavailableException>(() =>
                client.ValidateFilters(new FilterValidationRequestDto(null, null, null, null, "North")));
        }

        [Fact]
        public async Task ForwardBearerTokenHandler_ForwardsBearerHeaderToDownstreamService()
        {
            string? capturedAuth = null;
            var context = new DefaultHttpContext();
            context.Request.Headers.Authorization = "Bearer test-jwt-token";
            var accessor = new HttpContextAccessor { HttpContext = context };

            var handler = new ForwardBearerTokenHandler(accessor)
            {
                InnerHandler = new StubHandler(req =>
                {
                    capturedAuth = req.Headers.Authorization?.ToString();
                    return JsonResponse(HttpStatusCode.OK, new UserContractDto(Guid.NewGuid(), "a@b.edu", "Ada", "L", "North", null, null, true, DateTime.UtcNow, false));
                })
            };

            var http = new HttpClient(handler) { BaseAddress = new Uri("http://catalog.local/") };
            var client = new CatalogHttpClient(http);

            await client.RequireCurrentUser();

            Assert.Equal("Bearer test-jwt-token", capturedAuth);
        }

        private static CatalogHttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            var http = new HttpClient(new StubHandler(responder)) { BaseAddress = new Uri("http://catalog.local/") };
            return new CatalogHttpClient(http);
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
