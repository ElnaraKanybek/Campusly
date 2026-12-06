using System.Net;
using System.Text;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Services;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ConversationsApiTests
    {
        private sealed class RecordingHandler(HttpStatusCode status = HttpStatusCode.OK, string json = "{}") : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }

            public string? Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            }
        }

        private static (ConversationsApi Api, RecordingHandler Handler) Build(HttpStatusCode status = HttpStatusCode.OK, string json = "{}")
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns("token");
            var recorder = new RecordingHandler(status, json);
            var handler = new BearerTokenHandler(tokens) { InnerHandler = recorder };
            var client = new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
            return (new ConversationsApi(client), recorder);
        }

        [Fact]
        public async Task Start_PostsOnlyTheListingIdAndMessage_NeverABuyerId()
        {
            var listingId = Guid.NewGuid();
            var (api, handler) = Build(HttpStatusCode.Created, $$"""{"id":"{{Guid.NewGuid()}}","listingId":"{{listingId}}","buyerId":"{{Guid.NewGuid()}}","sellerId":"{{Guid.NewGuid()}}","createdAt":"2026-11-01T12:00:00Z","lastMessageAt":"2026-11-01T12:00:00Z","unreadCount":0}""");

            var result = await api.Start(listingId, "Hi!");

            Assert.Equal(HttpMethod.Post, handler.Request!.Method);
            Assert.Equal("http://api.test/api/conversations", handler.Request.RequestUri!.ToString());
            Assert.Contains("\"listingId\"", handler.Body);
            Assert.Contains("\"initialMessage\":\"Hi!\"", handler.Body);
            Assert.DoesNotContain("buyer", handler.Body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("sender", handler.Body, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(HttpStatusCode.Created, (HttpStatusCode)result.Status);
            Assert.Equal(listingId, result.Value!.ListingId);
        }

        [Fact]
        public async Task Send_PostsOnlyTheBody()
        {
            var id = Guid.NewGuid();
            var (api, handler) = Build(HttpStatusCode.Created, $$"""{"id":"{{Guid.NewGuid()}}","conversationId":"{{id}}","senderId":"{{Guid.NewGuid()}}","body":"hello","sentAt":"2026-11-01T12:00:00Z","readAt":null}""");

            var result = await api.Send(id, "hello");

            Assert.Equal($"http://api.test/api/conversations/{id}/messages", handler.Request!.RequestUri!.ToString());
            Assert.Equal("""{"body":"hello"}""", handler.Body);
            Assert.Equal("hello", result.Value!.Body);
        }

        [Fact]
        public async Task Messages_RequestsThePageAndSize()
        {
            var id = Guid.NewGuid();
            var (api, handler) = Build(json: "[]");

            var result = await api.Messages(id, 3, 50);

            Assert.Equal($"http://api.test/api/conversations/{id}/messages?page=3&pageSize=50", handler.Request!.RequestUri!.ToString());
            Assert.Empty(result.Value!);
        }

        [Fact]
        public async Task MarkRead_PostsWithNoBody()
        {
            var id = Guid.NewGuid();
            var (api, handler) = Build(HttpStatusCode.NoContent, "");

            var result = await api.MarkRead(id);

            Assert.Equal(HttpMethod.Post, handler.Request!.Method);
            Assert.Equal($"http://api.test/api/conversations/{id}/read", handler.Request.RequestUri!.ToString());
            Assert.Null(handler.Body);
            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task GetAll_AttachesTheBearerTokenAndReadsTheList()
        {
            var (api, handler) = Build(json: "[]");

            var result = await api.GetAll();

            Assert.Equal("Bearer token", handler.Request!.Headers.Authorization!.ToString());
            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task Get_Forbidden_IsReportedAsForbidden()
        {
            var (api, _) = Build(HttpStatusCode.Forbidden, """{"error":"User is not a participant in this conversation."}""");

            var result = await api.Get(Guid.NewGuid());

            Assert.True(result.IsForbidden);
            Assert.Equal("User is not a participant in this conversation.", result.Error);
        }
    }
}
