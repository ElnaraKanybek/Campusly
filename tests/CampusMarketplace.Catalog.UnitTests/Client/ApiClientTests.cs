using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CampusMarketplace.Client.Services;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ApiClientTests
    {
        private sealed record Item(int Id, string Name);

        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public HttpRequestMessage? LastRequest { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                return Task.FromResult(respond(request));
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        private static (ApiClient Client, StubHandler Stub) Build(string? token, Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns(token);
            var stub = new StubHandler(respond);
            var handler = new BearerTokenHandler(tokens) { InnerHandler = stub };
            var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") };
            return (new ApiClient(http), stub);
        }

        [Fact]
        public async Task Get_WithToken_SendsBearerHeaderToTheConfiguredBaseAddress()
        {
            var (client, stub) = Build("abc123", _ => Json(HttpStatusCode.OK, """{"id":1,"name":"Books"}"""));

            var item = await client.Get<Item>("api/categories/1");

            Assert.Equal(new AuthenticationHeaderValue("Bearer", "abc123"), stub.LastRequest!.Headers.Authorization);
            Assert.Equal("http://api.test/api/categories/1", stub.LastRequest.RequestUri!.ToString());
            Assert.Equal(new Item(1, "Books"), item);
        }

        [Fact]
        public async Task Get_WithoutToken_SendsNoAuthorizationHeader()
        {
            var (client, stub) = Build(null, _ => Json(HttpStatusCode.OK, """{"id":1,"name":"Books"}"""));

            await client.Get<Item>("api/categories/1");

            Assert.Null(stub.LastRequest!.Headers.Authorization);
        }

        [Fact]
        public async Task Get_Unauthorized_ThrowsApiUnauthorizedException()
        {
            var (client, _) = Build("expired", _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => client.Get<Item>("api/users/me"));
        }

        [Fact]
        public async Task Post_Unauthorized_ThrowsApiUnauthorizedException()
        {
            var (client, _) = Build("expired", _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => client.Post<object, Item>("api/users", new { firstName = "A" }));
        }

        [Theory]
        [InlineData(HttpStatusCode.NotFound)]
        [InlineData(HttpStatusCode.BadRequest)]
        [InlineData(HttpStatusCode.Forbidden)]
        [InlineData(HttpStatusCode.Conflict)]
        public async Task Get_OtherFailureStatus_ReturnsNullInsteadOfThrowing(HttpStatusCode status)
        {
            var (client, _) = Build("abc", _ => new HttpResponseMessage(status));

            Assert.Null(await client.Get<Item>("api/users/me"));
        }

        [Fact]
        public async Task Post_Success_SendsJsonBodyAndReadsTheResponse()
        {
            string? sentBody = null;
            var (client, stub) = Build("abc", request =>
            {
                sentBody = request.Content!.ReadAsStringAsync().Result;
                return Json(HttpStatusCode.Created, """{"id":7,"name":"Sports Gear"}""");
            });

            var created = await client.Post<object, Item>("api/categories", new { name = "Sports Gear" });

            Assert.Equal(HttpMethod.Post, stub.LastRequest!.Method);
            Assert.Contains("\"name\":\"Sports Gear\"", sentBody);
            Assert.Equal(7, created!.Id);
        }

        [Theory]
        [InlineData(HttpStatusCode.NoContent, true)]
        [InlineData(HttpStatusCode.NotFound, false)]
        public async Task Delete_ReportsWhetherTheApiAcceptedIt(HttpStatusCode status, bool expected)
        {
            var (client, stub) = Build("abc", _ => new HttpResponseMessage(status));

            Assert.Equal(expected, await client.Delete("api/categories/1"));
            Assert.Equal(HttpMethod.Delete, stub.LastRequest!.Method);
        }
    }
}
