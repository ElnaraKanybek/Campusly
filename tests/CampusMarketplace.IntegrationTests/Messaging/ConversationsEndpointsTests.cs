using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Messaging
{
    [Collection(ApiCollection.Name)]
    public sealed class ConversationsEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private readonly Guid sellerId = Guid.NewGuid();
        private readonly Guid buyerId = Guid.NewGuid();
        private Guid listingId;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();

            var seller = Seller();
            await CreateProfile(seller, "Sam");
            await CreateProfile(Buyer(), "Bea");

            var listing = await seller.PostAsJsonAsync("/api/listings", new
            {
                title = "Calculus textbook",
                description = "Barely used.",
                price = 40m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });
            Assert.Equal(HttpStatusCode.Created, listing.StatusCode);
            listingId = (await listing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        private HttpClient Seller()
        {
            return factory.CreateClient(TestTokenIssuer.Valid(sellerId, "users.write", "listings.write", "messages.read", "messages.write"));
        }

        private HttpClient Buyer()
        {
            return factory.CreateClient(TestTokenIssuer.Valid(buyerId, "users.write", "messages.read", "messages.write"));
        }

        private HttpClient Outsider()
        {
            return factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "messages.read", "messages.write"));
        }

        private static async Task CreateProfile(HttpClient caller, string firstName)
        {
            var response = await caller.PostAsJsonAsync("/api/users", new { firstName, lastName = "Tester", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        private async Task<Guid> StartConversation(string? initialMessage = "Is this still available?")
        {
            var response = await Buyer().PostAsJsonAsync("/api/conversations", new { listingId, initialMessage });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        [Fact]
        public async Task Start_NewConversation_Returns201WithTokenBuyerAndListingSeller()
        {
            var response = await Buyer().PostAsJsonAsync("/api/conversations", new { listingId, initialMessage = "Hi!" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(buyerId, body.GetProperty("buyerId").GetGuid());
            Assert.Equal(sellerId, body.GetProperty("sellerId").GetGuid());
            Assert.Equal(listingId, body.GetProperty("listingId").GetGuid());
        }

        [Fact]
        public async Task Start_BodyClaimsAnotherBuyer_IsIgnoredInFavourOfTheToken()
        {
            var spoofed = Guid.NewGuid();

            var response = await Buyer().PostAsJsonAsync("/api/conversations", new { listingId, buyerId = spoofed, initialMessage = "Hi!" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(buyerId, body.GetProperty("buyerId").GetGuid());
        }

        [Fact]
        public async Task Start_SecondTimeForSameListing_Returns200WithTheSameConversation()
        {
            var first = await StartConversation();

            var second = await Buyer().PostAsJsonAsync("/api/conversations", new { listingId, initialMessage = "Following up." });
            var body = await second.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Equal(first, body.GetProperty("id").GetGuid());
        }

        [Fact]
        public async Task Start_SellerOnOwnListing_Returns400WithError()
        {
            var response = await Seller().PostAsJsonAsync("/api/conversations", new { listingId });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Sellers cannot start a conversation about their own listing.", body.GetProperty("error").GetString());
        }

        [Fact]
        public async Task Start_UnknownListing_Returns404()
        {
            var response = await Buyer().PostAsJsonAsync("/api/conversations", new { listingId = Guid.NewGuid() });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Start_CallerWithoutProfile_Returns404()
        {
            var noProfile = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "messages.write"));

            var response = await noProfile.PostAsJsonAsync("/api/conversations", new { listingId });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Get_Participants_Return200AndOutsiderGets403()
        {
            var id = await StartConversation();

            Assert.Equal(HttpStatusCode.OK, (await Buyer().GetAsync($"/api/conversations/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Seller().GetAsync($"/api/conversations/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Outsider().GetAsync($"/api/conversations/{id}")).StatusCode);
        }

        [Fact]
        public async Task Get_UnknownConversation_Returns404()
        {
            var response = await Buyer().GetAsync($"/api/conversations/{Guid.NewGuid()}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Outsider_MessagesSendAndMarkRead_AllReturn403()
        {
            var id = await StartConversation();
            var outsider = Outsider();

            var messages = await outsider.GetAsync($"/api/conversations/{id}/messages");
            var send = await outsider.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "Let me in." });
            var read = await outsider.PostAsync($"/api/conversations/{id}/read", null);

            Assert.Equal(HttpStatusCode.Forbidden, messages.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, send.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        }

        [Fact]
        public async Task Send_ThenSellerReadsUnreadCountAndMarkReadClearsIt()
        {
            var id = await StartConversation("First message");
            var seller = Seller();

            var send = await Buyer().PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "  Second message  " });
            var sent = await send.Content.ReadFromJsonAsync<JsonElement>();
            var before = await seller.GetFromJsonAsync<JsonElement>("/api/conversations");

            Assert.Equal(HttpStatusCode.Created, send.StatusCode);
            Assert.Equal("Second message", sent.GetProperty("body").GetString());
            Assert.Equal(buyerId, sent.GetProperty("senderId").GetGuid());
            Assert.Equal(2, before[0].GetProperty("unreadCount").GetInt32());

            Assert.Equal(HttpStatusCode.NoContent, (await seller.PostAsync($"/api/conversations/{id}/read", null)).StatusCode);

            var after = await seller.GetFromJsonAsync<JsonElement>("/api/conversations");
            Assert.Equal(0, after[0].GetProperty("unreadCount").GetInt32());
        }

        [Fact]
        public async Task Send_BlankOrOversizedBody_Returns400()
        {
            var id = await StartConversation();
            var buyer = Buyer();

            var blank = await buyer.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "   " });
            var tooLong = await buyer.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = new string('a', 2001) });
            var maxLength = await buyer.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = new string('a', 2000) });

            Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
            Assert.Equal(HttpStatusCode.Created, maxLength.StatusCode);
        }

        [Fact]
        public async Task Messages_PageSizeOver100_Returns400AndPagingWorks()
        {
            var id = await StartConversation("one");
            var buyer = Buyer();
            await buyer.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "two" });
            await buyer.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "three" });

            var tooBig = await buyer.GetAsync($"/api/conversations/{id}/messages?pageSize=101");
            var pageTwo = await buyer.GetFromJsonAsync<JsonElement>($"/api/conversations/{id}/messages?page=2&pageSize=2");

            Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
            Assert.Equal(1, pageTwo.GetArrayLength());
            Assert.Equal("three", pageTwo[0].GetProperty("body").GetString());
        }

        [Fact]
        public async Task Messages_UnknownConversation_Returns404()
        {
            var response = await Buyer().GetAsync($"/api/conversations/{Guid.NewGuid()}/messages");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetAll_ReturnsOnlyTheCallersConversations()
        {
            await StartConversation();

            var mine = await Buyer().GetFromJsonAsync<JsonElement>("/api/conversations");
            var outsiders = await Outsider().GetFromJsonAsync<JsonElement>("/api/conversations");

            Assert.Equal(1, mine.GetArrayLength());
            Assert.Equal(0, outsiders.GetArrayLength());
        }

        [Fact]
        public async Task NoToken_AnyEndpoint_Returns401()
        {
            var anonymous = factory.CreateAnonymousClient();

            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/conversations")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/conversations", new { listingId })).StatusCode);
        }

        [Fact]
        public async Task ExpiredToken_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.Expired(buyerId, "messages.read", "messages.write"));

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conversations")).StatusCode);
        }

        [Fact]
        public async Task SellerReplies_BuyerInboxShowsUnreadOneAndMarkReadClearsIt()
        {
            var id = await StartConversation(initialMessage: null);
            var buyer = Buyer();

            var reply = await Seller().PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "Yes, still available." });
            var before = await buyer.GetFromJsonAsync<JsonElement>("/api/conversations");

            Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
            Assert.Equal(1, before[0].GetProperty("unreadCount").GetInt32());

            Assert.Equal(HttpStatusCode.NoContent, (await buyer.PostAsync($"/api/conversations/{id}/read", null)).StatusCode);

            var after = await buyer.GetFromJsonAsync<JsonElement>("/api/conversations");
            Assert.Equal(0, after[0].GetProperty("unreadCount").GetInt32());
        }

        [Fact]
        public async Task WrongIssuerToken_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.WrongIssuer(buyerId, "messages.read", "messages.write"));

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conversations")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/conversations", new { listingId })).StatusCode);
        }

        [Fact]
        public async Task ReadOnlyToken_OnWriteEndpoints_Returns403()
        {
            var id = await StartConversation();
            var readOnly = factory.CreateClient(TestTokenIssuer.Valid(buyerId, "messages.read"));

            var start = await readOnly.PostAsJsonAsync("/api/conversations", new { listingId });
            var send = await readOnly.PostAsJsonAsync($"/api/conversations/{id}/messages", new { body = "hi" });
            var read = await readOnly.PostAsync($"/api/conversations/{id}/read", null);

            Assert.Equal(HttpStatusCode.Forbidden, start.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, send.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        }

        [Fact]
        public async Task TokenWithoutMessagingScopes_OnAnyEndpoint_Returns403()
        {
            var id = await StartConversation();
            var noScopes = factory.CreateClient(TestTokenIssuer.Valid(buyerId, "users.read"));

            Assert.Equal(HttpStatusCode.Forbidden, (await noScopes.GetAsync("/api/conversations")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await noScopes.GetAsync($"/api/conversations/{id}/messages")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await noScopes.PostAsJsonAsync("/api/conversations", new { listingId })).StatusCode);
        }
    }
}
