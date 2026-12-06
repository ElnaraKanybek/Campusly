using System.Net;
using System.Text;
using CampusMarketplace.Client.Services;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class LocalUrlTests
    {
        [Theory]
        [InlineData("/")]
        [InlineData("/my-listings")]
        [InlineData("/listings/3fa85f64-5717-4562-b3fc-2c963f66afa6")]
        [InlineData("/search?q=calculus&page=2")]
        public void Local_SameSitePath_IsKept(string url)
        {
            Assert.Equal(url, LocalUrl.Local(url));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("my-listings")]
        [InlineData("https://evil.example/")]
        [InlineData("http://localhost:5100/")]
        [InlineData("//evil.example")]
        [InlineData("/\\evil.example")]
        [InlineData("javascript:alert(1)")]
        [InlineData("data:text/html,x")]
        public void Local_AnythingElse_BecomesHome(string? url)
        {
            Assert.Equal("/", LocalUrl.Local(url));
        }
    }

    public class ApiClientStatusTests
    {
        private sealed class StubHandler(HttpStatusCode status, string? json) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(status);
                if (json is not null)
                {
                    response.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                return Task.FromResult(response);
            }
        }

        private sealed record Thing(int Id);

        private static ApiClient Build(HttpStatusCode status, string? json = null)
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns("t");
            return new ApiClient(new HttpClient(new BearerTokenHandler(tokens) { InnerHandler = new StubHandler(status, json) }) { BaseAddress = new Uri("http://api.test/") });
        }

        [Fact]
        public async Task GetWithStatus_Success_CarriesTheStatusAndTheBody()
        {
            var result = await Build(HttpStatusCode.OK, """{"id":7}""").GetWithStatus<Thing>("api/things/7");

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpStatusCode.OK, result.Status);
            Assert.Equal(new Thing(7), result.Value);
        }

        [Theory]
        [InlineData(HttpStatusCode.NotFound)]
        [InlineData(HttpStatusCode.BadRequest)]
        [InlineData(HttpStatusCode.Conflict)]
        [InlineData(HttpStatusCode.InternalServerError)]
        public async Task GetWithStatus_Failure_KeepsTheStatusSoCallersCanTellThemApart(HttpStatusCode status)
        {
            var result = await Build(status, """{"error":"nope"}""").GetWithStatus<Thing>("api/things/7");

            Assert.False(result.IsSuccess);
            Assert.Equal(status, result.Status);
            Assert.Null(result.Value);
        }

        [Fact]
        public async Task GetWithStatus_Unauthorized_StillRaisesTheUnauthorizedException()
        {
            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => Build(HttpStatusCode.Unauthorized).GetWithStatus<Thing>("api/things/7"));
        }
    }
}
