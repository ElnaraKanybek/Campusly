using System.Net;
using System.Text;
using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ApiClientResultTests
    {
        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(respond(request));
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }

        private static ApiClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            return new ApiClient(new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("http://api.test/") });
        }

        [Fact]
        public async Task GetResult_Success_ReturnsTheValue()
        {
            var api = Client(_ => Json(HttpStatusCode.OK, """{"conditions":[],"campuses":[],"priceRanges":[],"categories":[{"id":3,"name":"Books"}]}"""));

            var result = await new FiltersApi(api).Options();

            Assert.True(result.IsSuccess);
            Assert.Equal("Books", result.Value!.Categories.Single().Name);
        }

        [Fact]
        public async Task DeleteResult_NoContent_IsSuccessfulWithoutAValue()
        {
            var api = Client(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

            var result = await api.DeleteResult("api/categories/1");

            Assert.True(result.IsSuccess);
            Assert.False(result.NetworkFailure);
            Assert.Equal((int)HttpStatusCode.NoContent, result.Status);
            Assert.Null(result.Value);
        }

        [Fact]
        public async Task GetResult_EmptySuccessBody_IsSuccessfulWithoutAValue()
        {
            var api = Client(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(string.Empty)
            });

            var result = await api.GetResult<FilterOptions>("api/filters/options");

            Assert.True(result.IsSuccess);
            Assert.False(result.NetworkFailure);
            Assert.Equal((int)HttpStatusCode.OK, result.Status);
            Assert.Null(result.Value);
        }

        [Fact]
        public async Task GetResult_ServerError_IsNotSuccessAndNotANetworkFailure()
        {
            var result = await new FiltersApi(Client(_ => Json(HttpStatusCode.InternalServerError, "{}"))).Options();

            Assert.False(result.IsSuccess);
            Assert.False(result.NetworkFailure);
            Assert.Equal(500, result.Status);
        }

        [Fact]
        public async Task GetResult_ConnectionFails_IsANetworkFailure()
        {
            var result = await new FiltersApi(Client(_ => throw new HttpRequestException("refused"))).Options();

            Assert.True(result.NetworkFailure);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public async Task GetResult_ApiUnreachable_ReturnsUnavailableInsteadOfThrowing()
        {
            var result = await new FiltersApi(Client(_ => throw new HttpRequestException("connection refused"))).Options();

            Assert.True(result.IsUnavailable);
            Assert.False(result.IsSuccess);
            Assert.Equal(ApiClient.UnavailableMessage, result.Error);
        }

        [Fact]
        public async Task GetResult_Timeout_IsANetworkFailure()
        {
            var result = await new FiltersApi(Client(_ => throw new TaskCanceledException("timeout"))).Options();

            Assert.True(result.NetworkFailure);
        }

        [Fact]
        public async Task GetResult_CallerCancelled_Propagates()
        {
            using var cts = new CancellationTokenSource();
            var api = Client(_ =>
            {
                cts.Cancel();
                throw new TaskCanceledException();
            });

            await Assert.ThrowsAsync<TaskCanceledException>(() => new FiltersApi(api).Options(cts.Token));
        }

        [Fact]
        public async Task Validate_PostsTheCriteriaAndReadsEveryError()
        {
            string? sent = null;
            var api = Client(request =>
            {
                sent = request.Content!.ReadAsStringAsync().Result;
                return Json(HttpStatusCode.OK, """{"isValid":false,"errors":["a","b"],"normalized":{"minPrice":null,"maxPrice":null,"condition":null,"categoryId":null,"campus":null}}""");
            });

            var result = await new FiltersApi(api).Validate(new FilterCriteria(-1, 5, "Good", null, null));

            Assert.Contains("\"minPrice\":-1", sent);
            Assert.Equal(["a", "b"], result.Value!.Errors);
        }

        [Fact]
        public async Task PostResult_BadRequest_CarriesTheApiMessages()
        {
            var api = Client(_ => Json(HttpStatusCode.BadRequest, """{"errors":["Minimum price cannot be negative."]}"""));

            var result = await new FiltersApi(api).Validate(new FilterCriteria(-1, null, null, null, null));

            Assert.Equal(400, result.Status);
            Assert.Equal(["Minimum price cannot be negative."], result.Messages);
        }

        [Theory]
        [InlineData("""{"error":"Page must be 1 or more."}""", new[] { "Page must be 1 or more." })]
        [InlineData("""{"errors":["x","y"]}""", new[] { "x", "y" })]
        [InlineData("""{"errors":{"file":["required"],"other":["a","b"]}}""", new[] { "required", "a", "b" })]
        [InlineData("""{"error":"e","errors":["x"]}""", new[] { "e", "x" })]
        [InlineData("""{"error":5}""", new string[0])]
        [InlineData("""[1,2]""", new string[0])]
        [InlineData("not json", new string[0])]
        [InlineData("", new string[0])]
        [InlineData(null, new string[0])]
        public void ErrorBody_Messages_ParsesEveryShapeTheApiUses(string? body, string[] expected)
        {
            Assert.Equal(expected, ApiErrorBody.Messages(body));
        }
    }
}
