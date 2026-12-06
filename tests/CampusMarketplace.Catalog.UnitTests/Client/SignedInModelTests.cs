using System.Net;
using System.Text;
using CampusMarketplace.Client.Pages;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    // What happens right after a student signs in: a profile means carry on, no profile means Create Profile.
    public class SignedInModelTests
    {
        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public int Calls { get; private set; }

            public HttpRequestMessage? LastRequest { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                LastRequest = request;
                return Task.FromResult(respond(request));
            }
        }

        private static (SignedInModel Model, StubHandler Stub) Build(Func<HttpRequestMessage, HttpResponseMessage> respond, string? token = "token-123")
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns(token);
            var stub = new StubHandler(respond);
            var http = new HttpClient(new BearerTokenHandler(tokens) { InnerHandler = stub }) { BaseAddress = new Uri("http://api.test/") };
            return (new SignedInModel(new ApiClient(http)), stub);
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        [Fact]
        public async Task SignedIn_ProfileExists_ContinuesToTheReturnUrl()
        {
            var (model, stub) = Build(_ => Json(HttpStatusCode.OK, $$"""{"id":"{{Guid.NewGuid()}}","email":"a@example.edu"}"""));

            var result = await model.OnGetAsync("/my-listings", CancellationToken.None);

            Assert.Equal("/my-listings", Assert.IsType<LocalRedirectResult>(result).Url);
            Assert.Equal("http://api.test/api/users/me", stub.LastRequest!.RequestUri!.ToString());
            Assert.Equal("Bearer", stub.LastRequest.Headers.Authorization!.Scheme);
            Assert.Equal("token-123", stub.LastRequest.Headers.Authorization.Parameter);
        }

        [Fact]
        public async Task SignedIn_NoProfile_GoesToCreateProfileAndKeepsWhereTheyWereHeading()
        {
            var (model, _) = Build(_ => Json(HttpStatusCode.NotFound, """{"error":"You don't have a profile yet."}"""));

            var result = await model.OnGetAsync("/my-listings?tab=sold", CancellationToken.None);

            Assert.Equal("/profile/create?returnUrl=%2Fmy-listings%3Ftab%3Dsold", Assert.IsType<LocalRedirectResult>(result).Url);
        }

        [Fact]
        public async Task SignedIn_NoReturnUrl_ContinuesHome()
        {
            var (model, _) = Build(_ => Json(HttpStatusCode.OK, $$"""{"id":"{{Guid.NewGuid()}}"}"""));

            var result = await model.OnGetAsync(null, CancellationToken.None);

            Assert.Equal("/", Assert.IsType<LocalRedirectResult>(result).Url);
        }

        [Fact]
        public async Task SignedIn_NoProfileAndNoReturnUrl_CreateProfileReturnsHome()
        {
            var (model, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

            var result = await model.OnGetAsync(null, CancellationToken.None);

            Assert.Equal("/profile/create?returnUrl=%2F", Assert.IsType<LocalRedirectResult>(result).Url);
        }

        [Theory]
        [InlineData("https://evil.example/steal")]
        [InlineData("//evil.example/steal")]
        [InlineData("/\\evil.example")]
        [InlineData("javascript:alert(1)")]
        public async Task SignedIn_ReturnUrlPointingElsewhere_IsReplacedByHome(string returnUrl)
        {
            var (model, _) = Build(_ => Json(HttpStatusCode.OK, $$"""{"id":"{{Guid.NewGuid()}}"}"""));

            var result = await model.OnGetAsync(returnUrl, CancellationToken.None);

            Assert.Equal("/", Assert.IsType<LocalRedirectResult>(result).Url);
        }

        [Theory]
        [InlineData("https://evil.example/steal")]
        [InlineData("//evil.example/steal")]
        public async Task SignedIn_NoProfileWithAForeignReturnUrl_CreateProfileStillReturnsHome(string returnUrl)
        {
            var (model, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

            var result = await model.OnGetAsync(returnUrl, CancellationToken.None);

            Assert.Equal("/profile/create?returnUrl=%2F", Assert.IsType<LocalRedirectResult>(result).Url);
        }

        [Theory]
        [InlineData(HttpStatusCode.InternalServerError)]
        [InlineData(HttpStatusCode.ServiceUnavailable)]
        [InlineData(HttpStatusCode.BadGateway)]
        public async Task SignedIn_ApiFails_ShowsAProblemInsteadOfGuessing(HttpStatusCode status)
        {
            var (model, _) = Build(_ => new HttpResponseMessage(status));

            var result = await model.OnGetAsync("/my-listings", CancellationToken.None);

            Assert.IsType<PageResult>(result);
            Assert.NotNull(model.Problem);
        }

        [Fact]
        public async Task SignedIn_ApiRejectsTheToken_ShowsAProblemRatherThanLoopingBackToSignIn()
        {
            var (model, stub) = Build(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

            var result = await model.OnGetAsync("/", CancellationToken.None);

            Assert.IsType<PageResult>(result);
            Assert.Contains("did not accept", model.Problem);
            Assert.Equal(1, stub.Calls);
        }

        [Fact]
        public async Task SignedIn_ApiUnreachable_ShowsAProblem()
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns("token-123");
            var http = new HttpClient(new BearerTokenHandler(tokens) { InnerHandler = new ThrowingHandler() }) { BaseAddress = new Uri("http://api.test/") };
            var model = new SignedInModel(new ApiClient(http));

            var result = await model.OnGetAsync("/", CancellationToken.None);

            Assert.IsType<PageResult>(result);
            Assert.Contains("could not be reached", model.Problem);
        }

        [Fact]
        public async Task SignedIn_ChecksTheProfileExactlyOnce()
        {
            var (model, stub) = Build(_ => Json(HttpStatusCode.OK, $$"""{"id":"{{Guid.NewGuid()}}"}"""));

            await model.OnGetAsync("/", CancellationToken.None);

            Assert.Equal(1, stub.Calls);
        }

        private sealed class ThrowingHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                throw new HttpRequestException("connection refused");
            }
        }
    }
}
