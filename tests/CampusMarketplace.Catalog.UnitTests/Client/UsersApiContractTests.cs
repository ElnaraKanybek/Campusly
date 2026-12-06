using System.Net;
using System.Text;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    // The client's side of the contract with the API: what it accepts, and what it does when the API is down or answers nonsense.
    public class UsersApiContractTests
    {
        private const string Profile = """
            {"id":"6f1c3a52-7a1e-4d55-9e7f-0b2d3c4e5f60","email":"riley@example.edu","firstName":"Riley","lastName":"Park","campus":"Downtown","phoneNumber":null,"bio":null,"isActive":true,"createdAt":"2026-11-01T10:00:00Z","hasProfilePicture":true}
            """;

        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(respond(request));
            }
        }

        private static UsersApi Api(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            return new UsersApi(new ApiClient(new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("http://api.test/") }));
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }

        [Fact]
        public async Task GetMe_DocumentedResponse_IsReadIntoTheClientModel()
        {
            var result = await Api(_ => Json(HttpStatusCode.OK, Profile)).GetMe();

            Assert.True(result.IsSuccess);
            Assert.Equal("Riley", result.Value!.FirstName);
            Assert.True(result.Value.HasProfilePicture);
        }

        [Fact]
        public async Task GetMe_ApiPredatingThePictureField_DefaultsToNoPicture()
        {
            var older = Profile.Replace(",\"hasProfilePicture\":true", string.Empty);

            var result = await Api(_ => Json(HttpStatusCode.OK, older)).GetMe();

            Assert.False(result.Value!.HasProfilePicture);
        }

        [Fact]
        public async Task GetMe_ApiAddingAFieldTheClientDoesNotKnow_StillWorks()
        {
            var newer = Profile.Replace("\"isActive\":true", "\"isActive\":true,\"somethingNew\":42");

            var result = await Api(_ => Json(HttpStatusCode.OK, newer)).GetMe();

            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task UploadPicture_SendsOneFilePartAsAPutToTheCallersOwnRoute()
        {
            HttpRequestMessage? seen = null;
            string? body = null;
            var api = Api(request =>
            {
                seen = request;
                body = request.Content!.ReadAsStringAsync().Result;
                return Json(HttpStatusCode.OK, Profile);
            });

            var result = await api.UploadPicture("me.png", "image/png", new MemoryStream([1, 2, 3]));

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpMethod.Put, seen!.Method);
            Assert.Equal("/api/users/me/picture", seen.RequestUri!.AbsolutePath);
            Assert.Contains("name=file", body);
            Assert.DoesNotContain("userId", body, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData(HttpStatusCode.ServiceUnavailable)]
        [InlineData(HttpStatusCode.BadGateway)]
        [InlineData(HttpStatusCode.InternalServerError)]
        public async Task GetMe_DependencyFailure_IsAResultNotAnException(HttpStatusCode status)
        {
            var result = await Api(_ => Json(status, """{"error":"Profile picture storage is unavailable. Try again later."}""")).GetMe();

            Assert.False(result.IsSuccess);
            Assert.Equal((int)status, result.Status);
        }

        [Fact]
        public async Task UploadPicture_Api503_IsReportedAsUnavailableWithTheApisSafeMessage()
        {
            var api = Api(_ => Json(HttpStatusCode.ServiceUnavailable, """{"error":"Profile picture storage is unavailable. Try again later."}"""));

            var result = await api.UploadPicture("me.png", "image/png", new MemoryStream([1]));

            Assert.True(result.IsUnavailable);
            Assert.Equal("Profile picture storage is unavailable. Try again later.", result.Error);
        }

        [Fact]
        public async Task GetMe_ApiUnreachable_IsReportedAsUnavailable()
        {
            var result = await Api(_ => throw new HttpRequestException("connection refused: 10.0.0.5:5000")).GetMe();

            Assert.True(result.IsUnavailable);
            Assert.True(result.IsNetworkFailure);
            Assert.DoesNotContain("10.0.0.5", result.Error);
        }

        [Theory]
        [InlineData("not json at all")]
        [InlineData("<html>502 Bad Gateway</html>")]
        [InlineData("""{"id":"not-a-guid"}""")]
        [InlineData("""{"id":5,"email":{"x":1}}""")]
        [InlineData("[1,2,3]")]
        public async Task GetMe_SuccessStatusWithAnInvalidBody_IsTreatedAsUnavailableNotACrash(string body)
        {
            var result = await Api(_ => Json(HttpStatusCode.OK, body)).GetMe();

            Assert.False(result.IsSuccess);
            Assert.True(result.IsUnavailable);
            Assert.Equal(ApiClient.UnavailableMessage, result.Error);
        }

        [Fact]
        public async Task GetMe_ErrorBodyThatIsHtml_ShowsNoRawMarkupToTheUser()
        {
            var result = await Api(_ => Json(HttpStatusCode.InternalServerError, "<html><body>Stack trace: C:\\inetpub\\secret.cs</body></html>")).GetMe();

            Assert.Empty(result.Messages);
        }

        [Fact]
        public async Task GetMe_Unauthorized_IsReportedSoThePageCanSendTheUserToSignIn()
        {
            var result = await Api(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)).GetMe();

            Assert.True(result.IsUnauthorized);
        }
    }
}
