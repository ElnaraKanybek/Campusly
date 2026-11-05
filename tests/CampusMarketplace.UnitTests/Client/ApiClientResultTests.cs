using System.Net;
using System.Text;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;
using NSubstitute;

namespace CampusMarketplace.UnitTests.Client
{
    public class ApiClientResultTests
    {
        private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(respond());
            }
        }

        private static ApiClient Build(Func<HttpResponseMessage> respond)
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns("token");
            var handler = new BearerTokenHandler(tokens) { InnerHandler = new StubHandler(respond) };
            return new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        [Fact]
        public async Task GetResult_Success_ReturnsTheValue()
        {
            var client = Build(() => Json(HttpStatusCode.OK, """{"id":3,"name":"Books","slug":"books","description":"d","isActive":true}"""));

            var result = await client.GetResult<CategoryItem>("api/categories/3");

            Assert.True(result.IsSuccess);
            Assert.Equal("Books", result.Value!.Name);
            Assert.Null(result.Error);
        }

        [Fact]
        public async Task GetResult_NotFound_IsNotFoundWithoutAnError()
        {
            var client = Build(() => new HttpResponseMessage(HttpStatusCode.NotFound));

            var result = await client.GetResult<CategoryItem>("api/categories/99");

            Assert.True(result.IsNotFound);
            Assert.False(result.IsSuccess);
            Assert.Null(result.Value);
            Assert.Null(result.Error);
        }

        [Fact]
        public async Task PostResult_BadRequest_CarriesTheApiErrorMessage()
        {
            var client = Build(() => Json(HttpStatusCode.BadRequest, """{"error":"First name is required and cannot exceed 50 characters."}"""));

            var result = await client.PostResult<CreateUserBody, UserItem>("api/users", new CreateUserBody("", "L", "C", null, null));

            Assert.True(result.IsBadRequest);
            Assert.Equal("First name is required and cannot exceed 50 characters.", result.Error);
        }

        [Fact]
        public async Task PostResult_Conflict_IsConflictWithMessage()
        {
            var client = Build(() => Json(HttpStatusCode.Conflict, """{"error":"You already have a profile."}"""));

            var result = await client.PostResult<CreateUserBody, UserItem>("api/users", new CreateUserBody("F", "L", "C", null, null));

            Assert.True(result.IsConflict);
            Assert.Equal("You already have a profile.", result.Error);
        }

        [Fact]
        public async Task PutResult_Forbidden_IsForbidden()
        {
            var client = Build(() => Json(HttpStatusCode.Forbidden, """{"error":"You can only change your own profile."}"""));

            var result = await client.PutResult<UpdateUserBody, UserItem>("api/users/1", new UpdateUserBody("F", "L", "C", null, null));

            Assert.True(result.IsForbidden);
            Assert.Equal("You can only change your own profile.", result.Error);
        }

        [Theory]
        [InlineData("not json at all")]
        [InlineData("[1,2,3]")]
        [InlineData("""{"other":"shape"}""")]
        public async Task GetResult_ErrorBodyWithoutAnErrorField_HasNoMessage(string body)
        {
            var client = Build(() => Json(HttpStatusCode.BadRequest, body));

            var result = await client.GetResult<CategoryItem>("api/categories");

            Assert.True(result.IsBadRequest);
            Assert.Null(result.Error);
        }

        [Fact]
        public async Task DeleteResult_NoContent_IsSuccessWithoutAValue()
        {
            var client = Build(() => new HttpResponseMessage(HttpStatusCode.NoContent));

            var result = await client.DeleteResult("api/categories/1");

            Assert.True(result.IsSuccess);
            Assert.Null(result.Value);
        }

        [Fact]
        public async Task GetResult_ApiUnreachable_ReturnsUnavailableInsteadOfThrowing()
        {
            var client = Build(() => throw new HttpRequestException("connection refused"));

            var result = await client.GetResult<CategoryItem>("api/categories");

            Assert.True(result.IsUnavailable);
            Assert.False(result.IsSuccess);
            Assert.Equal(ApiClient.UnavailableMessage, result.Error);
        }

        [Fact]
        public async Task PostResult_ApiUnreachable_ReturnsUnavailableInsteadOfThrowing()
        {
            var client = Build(() => throw new HttpRequestException("connection refused"));

            var result = await client.PostResult<CreateUserBody, UserItem>("api/users", new CreateUserBody("F", "L", "C", null, null));

            Assert.True(result.IsUnavailable);
        }

        [Fact]
        public async Task GetResult_Unauthorized_StillThrowsSoThePipelineCanRedirectToSignIn()
        {
            var client = Build(() => new HttpResponseMessage(HttpStatusCode.Unauthorized));

            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => client.GetResult<CategoryItem>("api/categories"));
        }
    }
}
